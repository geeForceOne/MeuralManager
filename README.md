# Meural Manager

A self-hosted web app for managing a Meural ("Canvas" digital art frame) cloud account — the
playlist and cleanup tools the official Meural app doesn't give you.

There's no separate account system — you sign in with your own Meural (Netgear) credentials, the
same ones you use in the Meural app.

This is an unofficial tool, not affiliated with or endorsed by Netgear or Meural. "Meural" and the
Meural logo are trademarks of their owner.

![Dashboard](docs/images/mm-dashboard.png)

## Playlists

The main page: a three-pane browser (playlist list, item grid, preview) for full playlist
management.

![Playlists](docs/images/mm-playlist.png)

- Create, rename, and delete playlists; install one onto a Canvas frame, or remove one from a frame
- Add existing uploads or new local images to a playlist, or remove images from one
- Crop an image to 16:9 or 9:16 non-destructively — a Revert to original button restores it later.
  Set each frame's orientation in Settings and the crop tool opens on the right format for the
  frames a playlist is installed on
- Get an AI-suggested name for an image (Claude or ChatGPT)
- Select multiple images and download them as a ZIP
- Pane sizes are remembered across visits

## All Pictures

Every uploaded image in the account, searchable and sortable, with which playlist(s) it's in —
rename or delete from here too.

## Orphan Uploads

Uploaded images no longer referenced by any playlist (Meural doesn't clean these up when you
delete a playlist that contained them) — back them up as a ZIP, then delete them.

## Unused Playlists

Playlists that exist in the account but aren't loaded on any Canvas frame — same backup-then-
delete flow.

## Frame Remote Control

A toolbar at the bottom of the app for controlling a Canvas frame directly: next/previous image,
power on/off, switching its loaded playlist, and a thumbnail of what's currently showing. Add
another frame (or a second set of controls for the same one) with the `+` button; each has its
own frame picker. Turn it off in Settings if it doesn't apply to you.

Unlike the rest of the app, this talks directly to the frame over your local network instead of
through Meural's cloud, so it needs:

- **A fixed local IP for the frame** — set a DHCP reservation for it in your router. This app
  only learns a frame's IP from an account scan, so if the IP changes afterward the toolbar shows
  that frame as unreachable until the next scan.
- **Network access from wherever this app runs** to that IP — the default Docker setup below
  works out of the box (outbound LAN access isn't blocked by container networking), but a more
  locked-down network setup might need adjusting.

## Immich (optional)

If you run [Immich](https://immich.app) for your photos, this app can browse it (by date, album,
or person) and upload photos straight into a Meural playlist. It's off by default — turn it on in
Settings, then enter your server URL and an API key.

Photos you pick go into an upload basket next to a preview pane. Rename them there (AI suggestions
included), see what's already in the target playlist, and crop on upload.

Can't decide between two similar shots? "Compare" pins one photo and shows every photo you click
next beside it (or in the same spot, to flip back and forth), then keeps the one you pick.

## Image Backup (optional)

If you run [MeuralImageBackup](https://github.com/geeForceOne/MeuralImageBackup), which keeps a
copy of every image your frames show, this app can browse that backup (by date or gallery) and
send images back to Meural, with the same basket, preview and upload as Immich. An open gallery
also has **Restore as playlist**, which recreates the whole gallery as a Meural playlist in one
click. It's off by default — turn it on in Settings, then enter the backup's URL and the token
from its Settings page.

## Smarter timeout handling

Meural often makes a change but answers slowly, so a plain timeout would report a failure for
something that actually worked. The app checks on Meural while it waits, and only reports a
failure once Meural confirms the change didn't happen. Uploads get two minutes instead of 30
seconds.

## When a scan fails

If Meural is slow or answers with an error, the scan tries that step up to three times. If it still
fails, the Dashboard says why and keeps the data from the previous scan. The Activity Log on the
Dashboard shows every step of the latest scan. The same lines go to the container log:

```
docker compose logs --timestamps | grep "Scan "
```

The scan's log lines contain IDs, counts and timings, but no email address, picture names or keys.

## Dates and times

Pick a region format and time zone in Settings. Every date and time in the app follows them:
upload dates, the last scan, the Activity Log and photo dates. The first guess comes from your
browser.

## Stats API

A small API that returns your playlist count, image count and last scan time, for dashboards like
[Homepage](https://gethomepage.dev). Create a token in Settings.

```powershell
Invoke-RestMethod http://localhost:8080/api/homepage/stats -Headers @{ 'X-API-Key' = '<token>' }
```

## Privacy and intended use

Meural Manager is meant to be self-hosted for your own Meural account, or for a household
that shares one server. It is not built to be offered as a public service.

- **Your Meural password is never stored.** Signing in gives the app a Meural session token,
  which is kept encrypted in your browser (and, while a thumbnail download runs, in the server's
  memory).
- **Not everything is encrypted at rest.** In the `/data/cache` volume, each signed-in account
  has a folder (named after its email) with a SQLite database, an image cache and the originals
  kept for "Revert to original". The database holds playlist and image names, your settings and
  the lists of Immich and Image Backup photos you uploaded. All of it is stored in readable form, so anyone with access to the server or the volume can read them. Only the
  Claude, OpenAI, Immich and Image Backup keys are encrypted, with the keys in `/data/keys`. The Homepage
  widget token is stored only as a hash.
- **Protect the host.** Run it on a machine you control. Keep it on your home network, or put it
  behind HTTPS and your own authentication if it's reachable from the internet. Anyone who can
  open the page can try to sign in with a Meural account.

## With Docker

Using docker compose:

```yaml
services:
  meuralmanager:
    image: ghcr.io/geeforceone/meuralmanager:latest
    container_name: meuralmanager
    ports:
      - 8080:8080
    volumes:
      - meuralmanager-keys:/data/keys
      - meuralmanager-cache:/data/cache
    restart: unless-stopped

volumes:
  meuralmanager-keys:
  meuralmanager-cache:
```

or docker run:

```bash
docker run -d --name meuralmanager \
  -p 8080:8080 \
  -v meuralmanager-keys:/data/keys \
  -v meuralmanager-cache:/data/cache \
  --restart unless-stopped \
  ghcr.io/geeforceone/meuralmanager:latest
```

## Build from source instead

```
git clone https://github.com/geeForceOne/MeuralManager.git
cd MeuralManager
docker build -f src/MeuralManager.Web/Dockerfile -t meuralmanager-web .
docker run -d --name meuralmanager -p 8080:8080 meuralmanager-web
```

## Development

```
dotnet build MeuralManager.slnx              # build everything
dotnet run --project src/MeuralManager.Web   # run locally (prints the localhost URL to sign in at)
```

See `CLAUDE.md` for the architecture.

## About this project

This project was developed entirely by [Claude Code](https://claude.com/claude-code), Anthropic's
AI coding agent. It is provided as-is, without warranty of any kind, express or implied. The
author accepts no responsibility or liability for any loss, damage, or account issues arising
from its use. Use at your own risk.

## License

Released under the [MIT License](LICENSE).
