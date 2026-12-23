🇩🇪 **Deutsch** | 🇬🇧 [English](README.en.md)

# MyCMS2026

![MyCMS2026 Dashboard](docs/TopIMG.png)

Ein schlankes, self-hosted Content-Management- und Team-Workspace-System auf Basis von **ASP.NET Core 10 / Razor Pages**. MyCMS2026 kombiniert klassische CMS-Funktionen (verwaltbare HTML-Seiten, Navigation, Bild-Uploads) mit einem geschützten internen Arbeitsbereich für Meetings, Projekte, Aufgaben, OKRs und Dokumenten-Ablage.

Die Datenhaltung erfolgt **dateibasiert über JSON** – es wird keine Datenbank benötigt. Das macht das System leichtgewichtig, portabel und einfach zu deployen.

---

## Funktionsumfang

**Content & Öffentlichkeit**
- Verwaltbare HTML-Seiten mit Inline-Editor (`Admin/EditHtmlPage`)
- Konfigurierbare Navigation und Menüstruktur
- Bildverwaltung mit sicherem Upload (kein SVG – XSS-Schutz)
- Download-Bereich für Dateien

**Interner Arbeitsbereich (Login erforderlich)**
- **Meetings** – Timeline, Detailansichten, Datei-Anhänge
- **Projekte** – inkl. Journal mit Datei-Anhängen
- **Pendenzen** & **Todos** – Aufgabenverwaltung mit Anhängen
- **OKR** – Objectives & Key Results
- **Vault** – abgesicherte, kontextbezogene Dokumenten-Ablage
- **Dashboard** mit modularen Widgets
- **Chatbot** (`wChatBot`) – bindet einen geschützten MasBot-Chatbot als Seite ein; nur angemeldete Benutzer mit Leserecht auf die Seite erhalten ein Zugangstoken. Mit „Datenquelle“ in MasBot liest der Bot zur Fragezeit Meetings, Tasks, Projekte, Downloads und deren Anhänge – nur aus den Gruppen des Benutzers (`/api/masbot`). Optional, braucht einen MasBot-Zugang (siehe [MasBot-Chatbot](#masbot-chatbot-widget-wchatbot))

**Administration**
- Benutzer-, Rollen- und Gruppenverwaltung
- Klassen- und Kontext-basierte Sichtbarkeitssteuerung
- Site-Konfiguration inkl. Offline-Modus
- Activity-Log
- Automatischer wöchentlicher E-Mail-Versand (Background-Service)

**Sicherheit**
- Cookie-basierte Authentifizierung (7 Tage, Sliding Expiration)
- Passwort-Hashing mit **BCrypt**
- Rate-Limiting auf Login / Passwort-Reset (10 Requests/Minute pro IP)
- HTML-Sanitizing von Benutzer-Rich-Text (Schutz vor Stored XSS)
- `X-Robots-Tag: noindex, nofollow` – kein Suchmaschinen-Indexing (`robots.txt` sperrt bewusst nicht, sonst sähen Suchmaschinen das `noindex` nie)
- Offline-Sperre für Nicht-Administratoren
- Setup-Assistent beim Erststart (kein Default-Admin im Code)

---

## Technologie-Stack

| Bereich        | Technologie                          |
|----------------|--------------------------------------|
| Framework      | ASP.NET Core 10 (Razor Pages)        |
| Sprache        | C# (Nullable + Implicit Usings)      |
| Datenhaltung   | JSON-Dateien in `App_Data/`          |
| Auth           | Cookie Authentication                |
| Passwörter     | BCrypt.Net-Next                      |
| E-Mail         | MailKit / MimeKit                    |
| HTML-Sicherheit| HtmlSanitizer (Ganss.Xss)            |
| Hosting        | IIS In-Process (ASP.NET Core Module)  |

---

## Voraussetzungen

- [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0)
- Optional: Visual Studio 2026 (für .NET 10 nötig)

---

## Nur installieren statt bauen?

Wer MyCMS2026 nur betreiben und nicht selbst kompilieren möchte, lädt die fertige Version unter **[Releases](https://github.com/mallemann/MyCMS2026/releases/latest)** herunter: ein ZIP mit einer leeren, kompilierten Instanz. Beim Setup lassen sich bei Bedarf Demodaten mitinstallieren. Installation siehe [Installation der fertigen Version](#installation-der-fertigen-version).

> Das frühere Repository `mycms2026-deploy-template` ist archiviert und wird nicht mehr nachgeführt. Neue Versionen gibt es nur noch unter Releases.

Dieses Repository hier (Quellcode) ist für Entwicklung, Anpassung und eigene Builds gedacht.

## Schnellstart (aus dem Quellcode)

```bash
# Repository klonen
git clone https://github.com/mallemann/MyCMS2026.git
cd MyCMS2026

# Abhängigkeiten wiederherstellen & starten
cd MyCMS2026
dotnet restore
dotnet run
```

Beim ersten Aufruf leitet die App automatisch auf `/Setup` weiter. Dort werden Site-Name, Basis-URL und der erste Administrator-Account angelegt. Optional lassen sich Demodaten (Gruppen, Klassen, Navigation, Rollen) laden. Es gibt **kein Standardkonto und kein Standardpasswort**.

Der Setup-Bereich ist nur offen, solange es **keinen Benutzer** gibt; sobald der erste Administrator angelegt ist, ist er gesperrt. Bestehende Benutzer überschreibt das Setup nie. (Bis Version 2.0.0 entschied stattdessen die Datei `App_Data/setup-complete`, und ohne `users.json` entstand ein Standard-Admin.)

**Instanz zurücksetzen:** `App_Data/` löschen (bzw. die JSON-Dateien darin, mindestens `users.json`) – beim nächsten Aufruf ist das Setup wieder offen, auch ohne Neustart der App. Auf dem Server beim ersten Deployment: `app_offline.htm` aktivieren, deployen, wieder entfernen und **sofort** `/Setup` aufrufen.

---

## Konfiguration

Die Konfiguration erfolgt über die üblichen `appsettings`-Dateien:

- `appsettings.json` – Basiskonfiguration (im Repository enthalten, ohne Secrets)
- `appsettings.Development.json` – lokale Entwicklung *(nicht im Repository)*
- `appsettings.Production.json` – Produktionsumgebung  *(nicht im Repository)*


Optionaler `PathBase` (für Betrieb in einem Unterverzeichnis) kann per Konfigurationsschlüssel `PathBase` gesetzt werden.

### MasBot-Chatbot (Widget `wChatBot`)

**Optional.** MasBot ist nicht Teil von MyCMS2026 und nicht in diesem Repository enthalten. Es ist ein separater Dienst für KI-Chatbots, den ich unter `masdrive.ch/masbot` betreibe. MyCMS2026 funktioniert vollständig ohne MasBot – ohne Konfiguration erscheint das Widget gar nicht erst.

**Zugang auf Anfrage:** Wer das Widget nutzen möchte, braucht zuerst ein Konto in MasBot. Anfragen bitte über das [Kontaktformular](https://masdrive.ch/myprojects/contact.php); ein Anspruch auf einen Zugang besteht nicht. Für den Betrieb hinterlegt man in MasBot unter **Mein Konto** einen eigenen API-Schlüssel eines KI-Anbieters (Anthropic, OpenAI oder xAI) und wählt beim Bot **Eigener Schlüssel** – die Kosten für die KI-Aufrufe laufen über dieses eigene Konto.

Mit Zugang steht das Widget in der Navigation zur Auswahl, sobald in `appsettings.Production.json` ein Abschnitt `MasBot` mit mindestens einem Bot eingetragen ist:

```json
"MasBot": {
  "BaseUrl": "https://masdrive.ch/masbot/",
  "TokenHours": 8,
  "Bots": {
    "<bot-id>": "<schlüssel>"
  }
}
```

1. In MasBot einen Bot anlegen und seine Wissensbasis einrichten (Website, Dokumente oder die Datenquelle unten). Dann beim Bot unter **Einbinden → Zugangsschutz** den Schutz einschalten; Bot-ID und Schlüssel (fertiger Abschnitt zum Kopieren) stehen dort. Zusätzlich unter **Allgemein → Weitere erlaubte Domains** die Domain der MyCMS-Instanz eintragen.
2. Abschnitt in `appsettings.Production.json` einfügen, App neu starten.
3. In **Navigation** eine Seite mit Widget `wChatBot` anlegen, ConfigString = Bot-ID. Wer die Seite lesen darf, regelt die Leserolle der Seite.

`Services/MasBotService.cs` erzeugt pro Seitenaufruf ein Token mit den effektiven Gruppen des Benutzers: `<ablauf>.<gruppen>.<hmac>`, HMAC-SHA256 über `masbot|<bot-id>|<ablauf>|<gruppen>`, gültig `TokenHours` (höchstens 24). Administratoren erhalten `*`. Der Schlüssel verlässt den Server nie. Wird er in MasBot neu erzeugt, muss er hier nachgetragen werden – bis dahin zeigt die Seite „Kein Zugang“.

#### Daten-Schnittstelle für MasBot (`/api/masbot`)

Ist in MasBot beim Bot die **Datenquelle** mit `https://<domain>/api/masbot` eingetragen, ruft der MasBot-Server während einer Antwort diese Schnittstelle auf (`Infrastructure/MasBotApi.cs`, Daten in `Services/MasBotDatenService.cs`):

| Werkzeug (`POST /api/masbot/…`) | Liefert |
|---|---|
| `ping` | Verbindungstest |
| `suchen` | Treffer in Meetings, Tasks, Projekten (inkl. Journal) und Downloads; Trefferlogik wie die Suche (`_wSearch`) |
| `meeting`, `task`, `projekt` | einen Eintrag vollständig, Text aus HTML aufbereitet (max. 60'000 Zeichen) |
| `anhang` | eine Datei (max. 25 MB) |

- Kein Cookie, keine Anmeldung: Zugang nur mit den Köpfen `X-MasBot-Bot` und `X-MasBot-Token` (Token aus dem Widget). Die **Gruppen im Token** filtern alles – gleiche Regel wie Listen und Suche (`Services/GruppenZugriff.cs`): Administrator alles, sonst nur Daten der eigenen Gruppen, Daten ohne Gruppe nur für Administratoren.
- Nur lesend. Nicht erreichbar: Pendenzen, OKR, Vault, Benutzer, Administration.
- Rate-Limit 120 Aufrufe pro Minute und Bot. Im Offline-Modus gesperrt wie die übrigen Seiten.

**Gruppenprüfung auf Detail- und Dateiseiten:** `Meetings/Detail`, `Meetings/File`, `Todos/Detail`, `Todos/File` und `Downloads/File` prüfen die Gruppe (vorher nur das Login). Wer einen Link auf einen Eintrag einer fremden Gruppe öffnet, sieht „Zugriff verweigert“. Einträge ohne Gruppe sind per Direktlink nur noch für Administratoren erreichbar – in Listen und Suche war das schon so.

---

## Projektstruktur

```
MyCMS2026/
├── MyCMS2026.sln
├── MyCMS2026/
│   ├── Program.cs              # Startup, Middleware, DI, Routing
│   ├── Pages/                  # Razor Pages (Account, Admin, Meetings,
│   │                           #   Projects, Todos, Pendenzen, Vault, OKR …)
│   │   ├── Shared/             # Layout
│   │   └── Widgets/            # Dashboard-Widgets
│   ├── Services/               # Fachlogik (User-, Meeting-, Project-,
│   │                           #   Vault-, WeeklyMail-Service …)
│   ├── Models/                 # Domänenmodelle
│   ├── Infrastructure/         # Page-Filter (Activity-Logging)
│   ├── App_Data/               # JSON-Datenhaltung + Uploads (Laufzeit)
│   │   └── demo/               # Demodaten für Setup
│   └── wwwroot/                # CSS, Icons, Manifest, robots.txt
```

---

## Datenhaltung

Alle Anwendungsdaten liegen als JSON-Dateien unter `App_Data/`. Laufzeitdaten (`App_Data/*.json`, Uploads) werden **nicht** ins Repository eingecheckt und beim Publish nicht mitkopiert – sie entstehen zur Laufzeit bzw. beim Setup. Für Backups genügt es, den Ordner `App_Data/` zu sichern.

---

## Installation der fertigen Version

Voraussetzung: Windows Server mit IIS (oder ein anderer Host für ASP.NET Core 10) und das **ASP.NET Core 10 Hosting Bundle** bzw. die .NET 10 Runtime.

1. `MyCMS2026-v<Version>.zip` unter [Releases](https://github.com/mallemann/MyCMS2026/releases/latest) herunterladen und in den Zielordner entpacken, z.B. `C:\inetpub\mycms\`. Die SHA256-Prüfsumme steht im Release-Text.
2. In IIS eine Website oder Anwendung auf diesen Ordner anlegen, mit **eigenem App-Pool**, «Kein verwalteter Code».
3. Dem App-Pool Schreibrechte auf `App_Data` geben: `icacls "C:\inetpub\mycms\App_Data" /grant "IIS AppPool\<App-Pool>:(OI)(CI)M"`
4. **Sofort im Browser aufrufen und den Setup-Assistenten abschliessen.** Wer eine frische Instanz als Erster aufruft, legt das Administratorkonto an – es gibt kein Standardpasswort.
5. Optional: SMTP unter **Admin → Site Configuration** einrichten.

**Update auf eine neuere Version:** `app_offline.htm` in den App-Ordner legen, alle Dateien des neuen ZIP kopieren – **ausser** `App_Data/` und einer angepassten `web.config` bzw. `appsettings.Production.json` –, dann `app_offline.htm` wieder entfernen.

---

## Deployment (aus dem Quellcode)

```bash
dotnet publish -c Release
```

Beim Publish werden Laufzeitdaten und `appsettings.Production.json` bewusst ausgeschlossen (siehe `MyCMS2026.csproj`). Das Hosting-Modell ist **In-Process** (`AspNetCoreHostingModel = InProcess`): Unter IIS läuft die App direkt im Worker-Prozess (`w3wp.exe`) über das ASP.NET Core Module – ohne Reverse-Proxy-Hop, mit höherem Durchsatz und geringerer Ressourcen-Last. Voraussetzung ist ein **eigener App-Pool pro App** (bei InProcess ist nur eine App pro Pool zulässig); der App-Pool wird auf „No Managed Code" gesetzt. Die Einstellung wirkt nur unter IIS – bei reinem Kestrel-Hosting wird sie ignoriert. Die im Repo enthaltene `app_offline.htm` kann für Wartungsfenster genutzt werden.

---

## Vollständige Dokumentation

Projektübersicht: https://masdrive.ch/myprojects/projects/mycms2026/

Eine Vollständige Dokumentation for Anwender und Administratoren:

Anwenderhandbuch:

https://masdrive.ch/myprojects/assets/media/2026/08/software/mycms2026-anwenderhandbuch.pdf

Administration 

https://masdrive.ch/myprojects/assets/media/2026/08/software/mycms2026-administration-sichtbarkeit.pdf

Installation und Inbetriebnahme (fertige Version aus Releases, .NET 10)

https://masdrive.ch/myprojects/assets/media/2026/08/software/mycms2026-installation-inbetriebnahme.pdf 

---

## Sicherheitshinweise

- Keine Secrets im Repository – produktive Zugangsdaten gehören ausschließlich in die nicht getrackte `appsettings.Production.json`.
- Das System ist standardmäßig für **nicht-öffentliche / interne Nutzung** ausgelegt (kein Suchmaschinen-Indexing, Offline-Sperre, Setup-geschützt).
- Vor dem Produktivbetrieb: eigenen Administrator anlegen und ein starkes Passwort verwenden.

---

## Lizenz

Lizenziert unter der **[PolyForm Noncommercial License 1.0.0](LICENSE.md)**.

Kurz gesagt: Jeder darf MyCMS2026 frei nutzen, verändern und weitergeben – für **nicht-kommerzielle** Zwecke (Hobby, Studium, private Nutzung, gemeinnützige und öffentliche Organisationen). **Nicht erlaubt** ist die kommerzielle Verwertung, insbesondere das Weiterverkaufen der Software. Für kommerzielle Nutzung bitte den Autor kontaktieren.

Copyright © 2026 Martin Allemann
