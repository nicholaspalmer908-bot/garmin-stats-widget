# Garmin Stats widget for Windows 11

This is a personal Windows 11 Widgets Board widget. It shows your own Garmin Connect stats at a glance. You install it on your PC. It is not a website and it is not published to the Microsoft Store.

The widget shows:

- Latest activity: type, date and time, duration, average heart rate, max heart rate, and calories
- Today's steps, plus your step goal when Garmin has one
- Resting heart rate
- Sleep score and Body Battery when Garmin has them

Small and medium sizes are supported (large works too). The widget refreshes about every 20 minutes, and it has a **Refresh** button.

## What you need

- Windows 11
- A Garmin Connect account
- A Garmin Connect Personal API key
- The .NET 8 SDK, used only to build the widget: [download .NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0)

You do not need Visual Studio.

## 1. Turn on Developer Mode

Windows only installs a local widget package when Developer Mode is on.

1. Open **Settings**.
2. Go to **Privacy & security** → **For developers**. On some Windows 11 versions this is **System** → **For developers**.
3. Turn **Developer Mode** on.
4. If Windows asks you to confirm, choose **Yes**.

## 2. Create your Garmin Personal API key

1. Open [Garmin Connect Personal API token](https://connect.garmin.com/app/settings/personalApiToken).
2. Sign in if Garmin asks.
3. Choose **Create Key**, accept the terms, pick an expiry, and create the key.
4. Copy the key. Garmin shows it only once.

Keep this key private. Do not paste it into chat, email, or this project.

## 3. Save the key on your PC

The widget never stores the key in the app package. It reads the key when it runs.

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

## 4. Build and install the widget

1. Install the [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0) if `dotnet --version` does not work in a new PowerShell window.
2. Open PowerShell.
3. Go to this project folder. Example:

```powershell
cd $HOME\Downloads\garmin-stats-widget
```

4. Run:

```powershell
powershell -ExecutionPolicy Bypass -File .\build-and-install.ps1
```

The script:

- restores packages
- runs the unit tests
- builds the widget
- creates `artifacts\GarminStatsWidget.msix`
- signs it with a certificate that stays on your PC
- installs the package

Windows may ask for administrator permission so it can trust the local development certificate. Approve that prompt. If install still fails, close PowerShell, right-click **Windows PowerShell**, choose **Run as administrator**, and run the same command again.

## 5. Add the widget to the Widgets Board

1. Press **Win+W**.
2. Click the **+** button.
3. Find **Garmin Stats** and add it.
4. Pin the small or medium size.

If the board still shows old content, click **Refresh** on the widget.

## Sample data mode

To check the layout without calling Garmin, set a user environment variable named `GARMIN_STATS_MOCK` to `1`, then sign out and back in. The widget shows sample stats, including a strength session on Dec 28 at 6:11 AM.

Turn mock mode off by deleting that variable when you want live data.

## If something goes wrong

| What you see | What to try |
| --- | --- |
| The widget is missing from the **+** list | Confirm Developer Mode is on, run `build-and-install.ps1` again, then reopen Win+W. |
| "Add your Garmin Personal API key" | Set `GARMIN_PERSONAL_API_KEY` or create `settings.json`, then sign out and back in. |
| Last saved stats plus a warning | Garmin or the network failed. The widget keeps the last good numbers until the next successful refresh. |
| Garmin refused the API key | Create a new key on the Garmin page and update the environment variable. |
| Install fails with a certificate error | Run the install script from an administrator PowerShell window. |

## For developers

```powershell
dotnet test .\tests\GarminStats.Tests\GarminStats.Tests.csproj
dotnet publish .\src\GarminStats.Widget\GarminStats.Widget.csproj -c Release -r win-x64 --self-contained true
```

The Garmin client follows the same Personal API flow as [indaco/garmin-personal-mcp](https://github.com/indaco/garmin-personal-mcp):

- Token: `POST https://personal.connectapi.garmin.com/personalapitoken-service/personal-api/personal-api-key/token` with `Authorization: ApiKey <key>`
- Data: `Authorization: Bearer <token>`
- Latest activity: `/activitylist-service/activities/search/activities`
- Daily summary: `/usersummary-service/usersummary/daily?calendarDate=yyyy-MM-dd`
- Sleep: `/sleep-service/sleep/dailySleep?date=yyyy-MM-dd`

This project is for personal, non-commercial use of the Garmin Connect Personal API. Garmin does not endorse it.
