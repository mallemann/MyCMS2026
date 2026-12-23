🇩🇪 [Deutsch](README.md) | 🇬🇧 **English**

# MyCMS2026

![MyCMS2026 Dashboard](docs/TopIMG.png)

A lightweight, self-hosted content management and team workspace system based on **ASP.NET Core 10 / Razor Pages**. MyCMS2026 combines classic CMS features (manageable HTML pages, navigation, image uploads) with a protected internal workspace for meetings, projects, tasks, OKRs and document storage.

Data is stored **file-based as JSON** – no database is required. This makes the system lightweight, portable and easy to deploy.

The user interface is in German.

---

## Features

**Content & public site**
- Manageable HTML pages with inline editor (`Admin/EditHtmlPage`)
- Configurable navigation and menu structure
- Image management with secure upload (no SVG – XSS protection)
- Download area for files

**Internal workspace (login required)**
- **Meetings** – timeline, detail views, file attachments
- **Projects** – incl. journal with file attachments
- **Pendenzen** (open items) & **Todos** – task management with attachments
- **OKR** – Objectives & Key Results
- **Vault** – secured, context-based document storage
- **Dashboard** with modular widgets
- **Chatbot** (`wChatBot`) – embeds a protected MasBot chatbot as a page; only logged-in users with read permission on the page receive an access token. With „Datenquelle" (data source) in MasBot, the bot reads meetings, tasks, projects, downloads and their attachments at question time – only from the user's groups (`/api/masbot`). Optional, requires a MasBot account (see [MasBot chatbot](#masbot-chatbot-widget-wchatbot))

**Administration**
- User, role and group management
- Class- and context-based visibility control
- Site configuration incl. offline mode
- Activity log
- Automatic weekly e-mail (background service)

**Security**
- Cookie-based authentication (7 days, sliding expiration)
- Password hashing with **BCrypt**
- Rate limiting on login / password reset (10 requests/minute per IP)
- HTML sanitizing of user rich text (protection against stored XSS)
- `X-Robots-Tag: noindex, nofollow` – no search engine indexing (`robots.txt` deliberately does not block, otherwise search engines would never see the `noindex`)
- Offline lock for non-administrators
- Setup wizard on first start (no default admin in the code)

---

## Technology stack

| Area           | Technology                           |
|----------------|--------------------------------------|
| Framework      | ASP.NET Core 10 (Razor Pages)        |
| Language       | C# (Nullable + Implicit Usings)      |
| Data storage   | JSON files in `App_Data/`            |
| Auth           | Cookie Authentication                |
| Passwords      | BCrypt.Net-Next                      |
| E-mail         | MailKit / MimeKit                    |
| HTML security  | HtmlSanitizer (Ganss.Xss)            |
| Hosting        | IIS In-Process (ASP.NET Core Module)  |

---

## Requirements

- [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0)
- Optional: Visual Studio 2026 (required for .NET 10)

---

## Just install instead of building?

If you only want to run MyCMS2026 and not compile it yourself, download the finished version under **[Releases](https://github.com/mallemann/MyCMS2026/releases/latest)**: a ZIP with an empty, compiled instance. During setup, demo data can be installed as well if needed. For installation see [Installing the finished version](#installing-the-finished-version).

> The former repository `mycms2026-deploy-template` is archived and no longer maintained. New versions are only available under Releases.

This repository (source code) is intended for development, customization and your own builds.

## Quick start (from source)

```bash
# Clone the repository
git clone https://github.com/mallemann/MyCMS2026.git
cd MyCMS2026

# Restore dependencies & start
cd MyCMS2026
dotnet restore
dotnet run
```

On first access the app automatically redirects to `/Setup`. There you create the site name, base URL and the first administrator account. Optionally, demo data (groups, classes, navigation, roles) can be loaded. There is **no default account and no default password**.

The setup area is only open while there is **no user**; as soon as the first administrator exists, it is locked. Setup never overwrites existing users. (Up to version 2.0.0 the file `App_Data/setup-complete` decided this instead, and without `users.json` a default admin was created.)

**Resetting an instance:** delete `App_Data/` (or the JSON files in it, at least `users.json`) – on the next request setup is open again, even without restarting the app. On the server for the first deployment: activate `app_offline.htm`, deploy, remove it again and **immediately** open `/Setup`.

---

## Configuration

Configuration uses the usual `appsettings` files:

- `appsettings.json` – base configuration (included in the repository, without secrets)
- `appsettings.Development.json` – local development *(not in the repository)*
- `appsettings.Production.json` – production environment  *(not in the repository)*


An optional `PathBase` (for running in a subdirectory) can be set via the configuration key `PathBase`.

### MasBot chatbot (widget `wChatBot`)

**Optional.** MasBot is not part of MyCMS2026 and not included in this repository. It is a separate service for AI chatbots that I run at `masdrive.ch/masbot`. MyCMS2026 works completely without MasBot – without configuration the widget does not appear at all.

**Access on request:** If you want to use the widget, you first need an account in MasBot. Please send requests via the [contact form](https://masdrive.ch/myprojects/contact.php); there is no entitlement to access. For operation, you store your own API key from an AI provider (Anthropic, OpenAI or xAI) in MasBot under **Mein Konto** (my account) and select **Eigener Schlüssel** (own key) for the bot – the costs of the AI calls are charged to that account.

With access, the widget becomes selectable in the navigation as soon as a `MasBot` section with at least one bot is entered in `appsettings.Production.json`:

```json
"MasBot": {
  "BaseUrl": "https://masdrive.ch/masbot/",
  "TokenHours": 8,
  "Bots": {
    "<bot-id>": "<schlüssel>"
  }
}
```

1. Create a bot in MasBot and set up its knowledge base (website, documents or the data source below). Then enable protection for the bot under **Einbinden → Zugangsschutz** (embed → access protection); bot ID and key (ready-made section to copy) are shown there. Also enter the domain of the MyCMS instance under **Allgemein → Weitere erlaubte Domains** (general → additional allowed domains).
2. Insert the section into `appsettings.Production.json`, restart the app.
3. In **Navigation**, create a page with widget `wChatBot`, ConfigString = bot ID. Who may read the page is controlled by the page's read role.

`Services/MasBotService.cs` creates a token per page view with the user's effective groups: `<ablauf>.<gruppen>.<hmac>` (expiry, groups, HMAC), HMAC-SHA256 over `masbot|<bot-id>|<ablauf>|<gruppen>`, valid for `TokenHours` (at most 24). Administrators get `*`. The key never leaves the server. If it is regenerated in MasBot, it must be updated here – until then the page shows „Kein Zugang" (no access).

#### Data interface for MasBot (`/api/masbot`)

If the **Datenquelle** (data source) of the bot in MasBot is set to `https://<domain>/api/masbot`, the MasBot server calls this interface while answering (`Infrastructure/MasBotApi.cs`, data in `Services/MasBotDatenService.cs`):

| Tool (`POST /api/masbot/…`) | Returns |
|---|---|
| `ping` | Connection test |
| `suchen` | Hits in meetings, tasks, projects (incl. journal) and downloads; matching logic like the search (`_wSearch`) |
| `meeting`, `task`, `projekt` | one entry in full, text prepared from HTML (max. 60,000 characters) |
| `anhang` | one file (max. 25 MB) |

- No cookie, no login: access only with the headers `X-MasBot-Bot` and `X-MasBot-Token` (token from the widget). The **groups in the token** filter everything – same rule as lists and search (`Services/GruppenZugriff.cs`): administrators see everything, otherwise only data of their own groups; data without a group only for administrators.
- Read-only. Not reachable: Pendenzen, OKR, Vault, users, administration.
- Rate limit 120 calls per minute and bot. Locked in offline mode like the other pages.

**Group check on detail and file pages:** `Meetings/Detail`, `Meetings/File`, `Todos/Detail`, `Todos/File` and `Downloads/File` check the group (previously only the login). Anyone opening a link to an entry of another group sees „Zugriff verweigert" (access denied). Entries without a group are now only reachable via direct link for administrators – in lists and search this was already the case.

---

## Project structure

```
MyCMS2026/
├── MyCMS2026.sln
├── MyCMS2026/
│   ├── Program.cs              # Startup, middleware, DI, routing
│   ├── Pages/                  # Razor Pages (Account, Admin, Meetings,
│   │                           #   Projects, Todos, Pendenzen, Vault, OKR …)
│   │   ├── Shared/             # Layout
│   │   └── Widgets/            # Dashboard widgets
│   ├── Services/               # Business logic (user, meeting, project,
│   │                           #   vault, weekly mail service …)
│   ├── Models/                 # Domain models
│   ├── Infrastructure/         # Page filters (activity logging)
│   ├── App_Data/               # JSON data storage + uploads (runtime)
│   │   └── demo/               # Demo data for setup
│   └── wwwroot/                # CSS, icons, manifest, robots.txt
```

---

## Data storage

All application data is stored as JSON files under `App_Data/`. Runtime data (`App_Data/*.json`, uploads) is **not** checked into the repository and not copied on publish – it is created at runtime or during setup. For backups, it is enough to back up the `App_Data/` folder.

---

## Installing the finished version

Requirement: Windows Server with IIS (or another host for ASP.NET Core 10) and the **ASP.NET Core 10 Hosting Bundle** or the .NET 10 runtime.

1. Download `MyCMS2026-v<Version>.zip` under [Releases](https://github.com/mallemann/MyCMS2026/releases/latest) and extract it into the target folder, e.g. `C:\inetpub\mycms\`. The SHA256 checksum is in the release text.
2. In IIS, create a website or application on this folder, with its **own app pool**, "No Managed Code".
3. Give the app pool write permission on `App_Data`: `icacls "C:\inetpub\mycms\App_Data" /grant "IIS AppPool\<App-Pool>:(OI)(CI)M"`
4. **Open it in the browser immediately and complete the setup wizard.** Whoever opens a fresh instance first creates the administrator account – there is no default password.
5. Optional: set up SMTP under **Admin → Site Configuration**.

**Updating to a newer version:** put `app_offline.htm` into the app folder, copy all files of the new ZIP – **except** `App_Data/` and a customized `web.config` or `appsettings.Production.json` –, then remove `app_offline.htm` again.

---

## Deployment (from source)

```bash
dotnet publish -c Release
```

On publish, runtime data and `appsettings.Production.json` are deliberately excluded (see `MyCMS2026.csproj`). The hosting model is **In-Process** (`AspNetCoreHostingModel = InProcess`): under IIS the app runs directly in the worker process (`w3wp.exe`) via the ASP.NET Core Module – without a reverse-proxy hop, with higher throughput and lower resource usage. This requires its **own app pool per app** (with InProcess only one app per pool is allowed); the app pool is set to "No Managed Code". The setting only takes effect under IIS – with plain Kestrel hosting it is ignored. The `app_offline.htm` included in the repo can be used for maintenance windows.

---

## Full documentation (German)

Project overview: https://masdrive.ch/myprojects/projects/mycms2026/

Full documentation for users and administrators:

User manual:

https://masdrive.ch/myprojects/assets/media/2026/08/software/mycms2026-anwenderhandbuch.pdf

Administration

https://masdrive.ch/myprojects/assets/media/2026/08/software/mycms2026-administration-sichtbarkeit.pdf

Installation and commissioning (finished version from Releases, .NET 10)

https://masdrive.ch/myprojects/assets/media/2026/08/software/mycms2026-installation-inbetriebnahme.pdf

---

## Security notes

- No secrets in the repository – production credentials belong exclusively in the untracked `appsettings.Production.json`.
- By default the system is designed for **non-public / internal use** (no search engine indexing, offline lock, setup-protected).
- Before production use: create your own administrator and use a strong password.

---

## License

Licensed under the **[PolyForm Noncommercial License 1.0.0](LICENSE.md)**.

In short: anyone may freely use, modify and share MyCMS2026 – for **non-commercial** purposes (hobby, study, private use, non-profit and public organizations). **Not allowed** is commercial exploitation, in particular reselling the software. For commercial use please contact the author.

Copyright © 2026 Martin Allemann
