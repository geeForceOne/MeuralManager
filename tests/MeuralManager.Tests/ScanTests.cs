using System.Net;
using System.Text.Json;
using MeuralManager.Core.Api;
using MeuralManager.Core.Data;
using MeuralManager.Core.Models;
using Microsoft.Data.Sqlite;

namespace MeuralManager.Tests;

public sealed class ScanTests : IDisposable
{
    private static readonly TimeSpan[] NoDelays = [TimeSpan.Zero, TimeSpan.Zero];
    private readonly string _dir = Directory.CreateTempSubdirectory("meural-scan-test").FullName;

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        Directory.Delete(_dir, recursive: true);
    }

    private sealed class Lines : List<string>, IProgress<string>
    {
        public void Report(string value) => Add(value);
    }

    [Fact]
    public async Task Read_succeeds_after_two_passing_failures()
    {
        var calls = 0;
        var log = new Lines();
        var result = await ReadRetry.RunAsync(_ => ++calls switch
        {
            1 => throw new TaskCanceledException(),
            2 => throw new HttpRequestException("x", null, HttpStatusCode.BadGateway),
            _ => Task.FromResult("ok"),
        }, "test", log, CancellationToken.None, NoDelays);

        Assert.Equal("ok", result);
        Assert.Equal(3, calls);
        Assert.Equal(2, log.Count);
    }

    [Fact]
    public async Task Read_gives_up_after_three_attempts()
    {
        var calls = 0;
        await Assert.ThrowsAsync<TaskCanceledException>(() => ReadRetry.RunAsync<string>(
            _ => { calls++; throw new TaskCanceledException(); }, "test", null, CancellationToken.None, NoDelays));
        Assert.Equal(3, calls);
    }

    [Fact]
    public async Task Read_is_not_repeated_once_canceled()
    {
        using var cts = new CancellationTokenSource();
        var calls = 0;
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => ReadRetry.RunAsync<string>(
            _ => { calls++; cts.Cancel(); throw new OperationCanceledException(); }, "test", null, cts.Token, NoDelays));
        Assert.Equal(1, calls);
    }

    [Theory]
    [InlineData(401, false)]
    [InlineData(404, false)]
    [InlineData(429, true)]
    [InlineData(500, true)]
    [InlineData(504, true)]
    public void Only_passing_errors_are_repeated(int status, bool expected) =>
        Assert.Equal(expected, ReadRetry.IsTransient(new HttpRequestException("x", null, (HttpStatusCode)status)));

    [Fact]
    public void Unreadable_answer_is_repeated_but_expired_session_is_not()
    {
        Assert.True(ReadRetry.IsTransient(new JsonException()));
        Assert.False(ReadRetry.IsTransient(new MeuralInvalidAuthException("expired")));
    }

    [Fact]
    public async Task Repeated_entries_do_not_fail_the_save()
    {
        var store = new PlaylistCacheStore(Path.Combine(_dir, "cache.db"));
        var log = new Lines();
        var gallery = new MeuralGallery { Id = 1, Name = "Lakes", ItemIds = [10, 11, 10] };
        var item = new MeuralItem { Id = 10, Name = "Dawn" };
        var device = new MeuralDevice { Id = 5, Alias = "Hall" };

        await store.ReplaceAllAsync(
            [gallery, gallery], [item, new MeuralItem { Id = 11, Name = "Dusk" }, item], [device, device],
            [(5, 1), (5, 1)], log, CancellationToken.None);

        Assert.Equal([10L, 11L], Assert.Single(await store.GetGalleriesAsync(CancellationToken.None)).ItemIds!.Order());
        Assert.Equal(2, (await store.GetAllItemsAsync(CancellationToken.None)).Count);
        Assert.Single(await store.GetDevicesAsync(CancellationToken.None));
        Assert.Single((await store.GetDeviceGalleriesAsync(CancellationToken.None))[5]);
        Assert.NotNull(await store.GetLastRefreshedUtcAsync(CancellationToken.None));
        Assert.Equal(5, log.Count(l => l.StartsWith("Ignored")));
    }
}
