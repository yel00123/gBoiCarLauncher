using System;
using System.IO;
using System.Net.Http;
using System.Text.Json;
using System.Threading.Tasks;
using Android.App;
using Android.Content;
using Android.Widget;
using AndroidX.Core.Content;

namespace gBoiCarLauncher
{
    public class UpdateChecker
    {
        private const string RepoApiUrl = "https://api.github.com/repos/yel00123/gBoiCarLauncher/releases/latest";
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
                    .SetMessage($"Available na ang {newVersion} ng gBoiCarLauncher. I-download at i-install na ba?")
                    .SetPositiveButton("Oo, Update", async (s, e) => await DownloadAndInstallApk(newVersion, apkUrl))
                    .SetNegativeButton("Mamaya na", (s, e) => { })
                    .Show();
            });
        }

        private async Task DownloadAndInstallApk(string newVersion, string apkUrl)
        {
            try
            {
                _activity.RunOnUiThread(() =>
                    Toast.MakeText(_activity, "Nagda-download ng update...", ToastLength.Long)?.Show()
                );

                using var client = new HttpClient();
                var apkBytes = await client.GetByteArrayAsync(apkUrl);

                var apkFile = new Java.IO.File(_activity.GetExternalFilesDir(null), "update.apk");
                await File.WriteAllBytesAsync(apkFile.AbsolutePath, apkBytes);

                var prefs = _activity.GetSharedPreferences("gBoiPrefs", FileCreationMode.Private);
                prefs?.Edit()?.PutString("installed_version", newVersion)?.Apply();

                var apkUri = FileProvider.GetUriForFile(_activity, $"{_activity.PackageName}.fileprovider", apkFile);

                var intent = new Intent(Intent.ActionView);
                intent.SetDataAndType(apkUri, "application/vnd.android.package-archive");
                intent.AddFlags(ActivityFlags.GrantReadUriPermission);
                intent.AddFlags(ActivityFlags.NewTask);

                _activity.StartActivity(intent);
            }
            catch (Exception ex)
            {
                _activity.RunOnUiThread(() =>
                    Toast.MakeText(_activity, $"Update failed: {ex.Message}", ToastLength.Long)?.Show()
                );
            }
        }
    }
}
