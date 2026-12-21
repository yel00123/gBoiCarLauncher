using System;
using System.Net.Http;
using System.Text.Json;
using System.Threading.Tasks;
using Android.App;
using Android.Content;
using Android.OS;
using Android.Widget;

namespace gBoiCarLauncher
{
    public class UpdateChecker
    {
        private const string RepoApiUrl = "http://schemas.android.com/apk/res/android";
        private readonly Activity _activity;

        public UpdateChecker(Activity activity)
        {
            _activity = activity;
        }

        public async Task CheckForUpdatesAsync()
        {
            try
            {
                using var client = new HttpClient();
                client.DefaultRequestHeaders.UserAgent.ParseAdd("gBoiCarLauncher-Updater");

                var json = await client.GetStringAsync(RepoApiUrl);
                using var doc = JsonDocument.Parse(json);
                var root = doc.RootElement;

                string latestTag = root.GetProperty("tag_name").GetString() ?? "";

                var prefs = _activity.GetSharedPreferences("gBoiPrefs", FileCreationMode.Private);
                string currentVersion = prefs?.GetString("installed_version", "v1.0.0") ?? "v1.0.0";

                if (!string.IsNullOrEmpty(latestTag) && latestTag != currentVersion)
                {
                    var assets = root.GetProperty("assets");
                    if (assets.GetArrayLength() > 0)
                    {
                        string apkUrl = assets[0].GetProperty("browser_download_url").GetString() ?? "";
                        ShowUpdateDialog(latestTag, apkUrl);
                    }
                }
            }
            catch
            {
                // Tahimik lang kung walang internet/hotspot
            }
        }

        private void ShowUpdateDialog(string newVersion, string apkUrl)
        {
            _activity.RunOnUiThread(() =>
            {
                new AlertDialog.Builder(_activity)
                    .SetTitle("May Bagong Update!")
                    .SetMessage($"Available na ang {newVersion} ng gBoiCarLauncher. I-download na ba sa head unit?")
                    .SetPositiveButton("Oo, Download", (s, e) => StartSystemDownload(newVersion, apkUrl))
                    .SetNegativeButton("Mamaya na", (s, e) => { })
                    .Show();
            });
        }

        private void StartSystemDownload(string newVersion, string apkUrl)
        {
            try
            {
                var request = new DownloadManager.Request(Android.Net.Uri.Parse(apkUrl));
                request.SetTitle("gBoiCarLauncher Update");
                request.SetDescription($"Downloading {newVersion}...");
                request.SetNotificationVisibility(DownloadVisibility.VisibleNotifyCompleted);
                request.SetDestinationInExternalPublicDir(Android.OS.Environment.DirectoryDownloads, $"gBoiCarLauncher-{newVersion}.apk");

                var manager = (DownloadManager?)_activity.GetSystemService(Context.DownloadService);
                manager?.Enqueue(request);

                var prefs = _activity.GetSharedPreferences("gBoiPrefs", FileCreationMode.Private);
                prefs?.Edit()?.PutString("installed_version", newVersion)?.Apply();

                Toast.MakeText(_activity, "Nagda-download na! I-tap ang notification o buksan ang Downloads folder para i-install.", ToastLength.Long)?.Show();
            }
            catch (Exception ex)
            {
                Toast.MakeText(_activity, $"Download error: {ex.Message}", ToastLength.Long)?.Show();
            }
        }
    }
}
