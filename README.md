# Garmin Stats widget for Windows 11

This is a personal Windows 11 Widgets Board widget. It shows your own Garmin Connect stats at a glance. You install it on your PC. It is not a website and it is not published to the Microsoft Store.

The widget shows:

- Latest activity: type, date and time, duration, average heart rate, max heart rate, and calories
- Today's steps, plus your step goal when Garmin has one
- Today's total calories burned (active plus resting), with active calories when Garmin has them
- Resting heart rate
- Sleep score and Body Battery when Garmin has them

Small and medium sizes are supported (large works too). The widget refreshes about every 20 minutes, and it has a **Refresh** button.

The same package also includes a desktop card with those stats. Windows 11 cannot pin Widgets Board widgets to the desktop, so the card sits on the desktop behind normal windows. It starts with Windows, and you can open it from the Start menu by launching **Garmin Stats**. The app also checks the published App Installer feed and applies a newer package even while the widget and desktop card are running.

After the one-time install below, Windows App Installer checks for a new signed build on launch and in the background, so you do not need to rebuild or rerun a local PowerShell build.

## What you need

- Windows 11
- A Garmin Connect account
- A Garmin Connect Personal API key

You do not need Visual Studio or the .NET SDK for the normal install.

## 1. Save your Garmin key

The widget never stores the key in the app package. It reads the key when it runs.

1. Open [Garmin Connect Personal API token](https://connect.garmin.com/app/settings/personalApiToken).
2. Sign in if Garmin asks.
3. Choose **Create Key**, accept the terms, pick an expiry, and create the key.
4. Copy the key. Garmin shows it only once.

Keep this key private. Do not paste it into chat, email, or this project.

### Option A: user environment variable (recommended)

1. Press the Windows key, type **environment**, and open **Edit environment variables for your account**.
2. Under **User variables**, click **New**.
3. Set the name to `GARMIN_PERSONAL_API_KEY`.
4. Paste your key as the value.
5. Click **OK** on every dialog.

If the widget is already open, sign out of Windows and sign back in so it can see the new variable.

### Option B: settings file

If you would rather not use an environment variable:

1. Press Win+R, type `%LOCALAPPDATA%\GarminStatsWidget`, and press Enter. If the folder does not exist, create it.
2. Create a file named `settings.json` with this content, using your real key:

```json
{
  "apiKey": "paste-your-key-here"
}
```

The environment variable wins if both are set.

If the widget cannot find a key, it shows a clear **add your key** message.

## 2. Install the widget once

1. If Windows asks, turn on sideloading: **Settings** → **System** → **For developers** (or **Privacy & security** → **For developers**) → **Developer Mode**.
2. Right-click **Windows PowerShell** and choose **Run as administrator**.
3. Run:

```powershell
Invoke-WebRequest https://raw.githubusercontent.com/nicholaspalmer908-bot/garmin-stats-widget/main/install-from-web.ps1 -OutFile $env:TEMP\install-from-web.ps1
powershell -ExecutionPolicy Bypass -File $env:TEMP\install-from-web.ps1
```

Or, from a clone of this repo:

```powershell
powershell -ExecutionPolicy Bypass -File .\install-from-web.ps1
```

The script trusts the public release certificate, removes an older locally signed `Nick.GarminStats` package if its signer is different, and installs from:

https://github.com/nicholaspalmer908-bot/garmin-stats-widget/releases/download/latest/GarminStatsWidget.appinstaller

Approve the administrator prompt if Windows asks.

## 3. Add the widget to the Widgets Board

1. Press **Win+W**.
2. Click the **+** button.
3. Find **Garmin Stats** and add it.
4. Pin the small or medium size.

If the board still shows old content, click **Refresh** on the widget.

Windows then keeps the widget current from that App Installer URL. You do not rerun the install script for later updates.

## 4. Desktop card

After the update installs, launch **Garmin Stats** once from the Start menu if the desktop card is not already visible. The card:

- shows the same stats as the widget
- stays on the desktop, behind normal windows
- can be dragged, and remembers its position
- follows Windows dark and light theme
- refreshes about every 20 minutes

Right-click the card or the tray icon for **Refresh**, **Lock position**, **Start with Windows**, and **Quit**.

## Sample data mode

To check the layout without calling Garmin, set a user environment variable named `GARMIN_STATS_MOCK` to `1`, then sign out and back in. The widget shows sample stats, including a strength session on Dec 28 at 6:11 AM.

Turn mock mode off by deleting that variable when you want live data.

## If something goes wrong

| What you see | What to try |
| --- | --- |
| The widget is missing from the **+** list | Confirm Developer Mode is on, run `install-from-web.ps1` again, then reopen Win+W. |
| The desktop card is missing | Launch **Garmin Stats** from the Start menu. Right-click the tray icon and confirm **Start with Windows** is on. |
| "Add your Garmin Personal API key" | Set `GARMIN_PERSONAL_API_KEY` or create `settings.json`, then sign out and back in. |
| Last saved stats plus a warning | Garmin or the network failed. The widget keeps the last good numbers until the next successful refresh. |
| Garmin refused the API key | Create a new key on the Garmin page and update the environment variable. |
| Install fails with a certificate error | Run the install script from an administrator PowerShell window. |
| Install fails because the latest release is missing | Wait until the GitHub Actions publish workflow has finished successfully, then run the install script again. |

## For developers

Local builds still work with `build-and-install.ps1`. That path needs the [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0) and signs with a certificate that stays on your PC.

```powershell
dotnet test .\tests\GarminStats.Tests\GarminStats.Tests.csproj
dotnet publish .\src\GarminStats.Widget\GarminStats.Widget.csproj -c Release -r win-x64 --self-contained true
powershell -ExecutionPolicy Bypass -File .\build-and-install.ps1
```

Pushes to `main` run `.github/workflows/publish-widget.yml`. That workflow tests the app, bumps the MSIX version from the Actions run number, signs with the stable certificate stored in GitHub secrets, and publishes the MSIX plus `.appinstaller` to the `latest` release.

The Garmin client follows the same Personal API flow as [indaco/garmin-personal-mcp](https://github.com/indaco/garmin-personal-mcp):

- Token: `POST https://personal.connectapi.garmin.com/personalapitoken-service/personal-api/personal-api-key/token` with `Authorization: ApiKey <key>`
- Data: `Authorization: Bearer <token>`
- Latest activity: `/activitylist-service/activities/search/activities`
- Daily summary: `/usersummary-service/usersummary/daily?calendarDate=yyyy-MM-dd` (`totalKilocalories`, `activeKilocalories`, `bmrKilocalories`)
- Daily summary fallback: `/usersummary-service/v2/dailysummaries` (`calories.burnedTotal`, `calories.burnedActive`, `calories.burnedResting`)
- Sleep: `/sleep-service/sleep/dailySleep?date=yyyy-MM-dd`

This project is for personal, non-commercial use of the Garmin Connect Personal API. Garmin does not endorse it.
