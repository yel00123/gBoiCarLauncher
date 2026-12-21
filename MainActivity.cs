using System;
using System.Linq;
using Android.App;
using Android.Content;
using Android.Content.PM;
using Android.Graphics;
using Android.Locations;
using Android.Media;
using Android.OS;
using Android.Runtime;
using Android.Views;
using Android.Webkit;
using Android.Widget;
using Orientation = Android.Widget.Orientation;

[assembly: Android.App.UsesPermission(Android.Manifest.Permission.AccessFineLocation)]
[assembly: Android.App.UsesPermission(Android.Manifest.Permission.AccessCoarseLocation)]
[assembly: Android.App.UsesPermission(Android.Manifest.Permission.Internet)]
[assembly: Android.App.UsesPermission(Android.Manifest.Permission.AccessNetworkState)]
[assembly: Android.App.UsesPermission(Android.Manifest.Permission.QueryAllPackages)]

namespace gBoiCarLauncher
{
    [Activity(
        Label = "gBoiCarLauncher",
        MainLauncher = true,
        LaunchMode = LaunchMode.SingleTask,
        ScreenOrientation = ScreenOrientation.Landscape,
        Theme = "@android:style/Theme.NoTitleBar.Fullscreen",
        Exported = true)]
    [IntentFilter(
        new[] { Intent.ActionMain },
        Categories = new[] {
            Intent.CategoryHome,
            Intent.CategoryDefault,
            Intent.CategoryLauncher
        })]
    public class MainActivity : Activity, ILocationListener
    {
        private LocationManager? _locationManager;
        private TextView? _speedText, _odometerText, _tripTimerText, _dateTimeText, _badgeText;
        private WebView? _mapWebView;
        private Handler? _uiHandler;
        private double _totalOdometerKm = 0.0;
        private Location? _lastLocation;
        private long _tripStartMillis;
        private int _rgbStep = 0;

        private const string TomTomApiKey = "YOUR_TOMTOM_API_KEY";

        protected override void OnCreate(Bundle? savedInstanceState)
        {
            base.OnCreate(savedInstanceState);

            var updater = new UpdateChecker(this);
            _ = updater.CheckForUpdatesAsync();

            Window?.AddFlags(WindowManagerFlags.KeepScreenOn);
            _tripStartMillis = SystemClock.ElapsedRealtime();

            var prefs = GetSharedPreferences("gBoiPrefs", FileCreationMode.Private);
            _totalOdometerKm = prefs?.GetFloat("odometer_km", 0f) ?? 0f;

            BuildCockpitUI();
            SetupLocation();
            StartClockAndRgbLoop();
        }

        private void BuildCockpitUI()
        {
            var root = new LinearLayout(this) { Orientation = Orientation.Horizontal };
            root.SetBackgroundColor(Color.ParseColor("#0B0E14"));
            root.SetPadding(16, 16, 16, 16);

            var leftPanel = new LinearLayout(this) { Orientation = Orientation.Vertical };
            leftPanel.SetGravity(GravityFlags.CenterHorizontal);
            var leftParams = new LinearLayout.LayoutParams(0, ViewGroup.LayoutParams.MatchParent, 1.15f);
            leftParams.SetMargins(0, 0, 12, 0);
            leftPanel.LayoutParameters = leftParams;
            leftPanel.SetBackgroundColor(Color.ParseColor("#141923"));
            leftPanel.SetPadding(16, 12, 16, 12);

            var topRow = new LinearLayout(this) { Orientation = Orientation.Horizontal };
            _badgeText = new TextView(this) { Text = " gBoi ", TextSize = 16f };
            _badgeText.SetTypeface(Typeface.SansSerif, TypefaceStyle.BoldItalic);
            _badgeText.SetTextColor(Color.Cyan);

            _dateTimeText = new TextView(this) { Text = DateTime.Now.ToString("ddd, MMM dd  hh:mm tt"), TextSize = 14f, Gravity = GravityFlags.End };
            _dateTimeText.SetTextColor(Color.LightGray);
            _dateTimeText.LayoutParameters = new LinearLayout.LayoutParams(0, ViewGroup.LayoutParams.WrapContent, 1f);

            topRow.AddView(_badgeText);
            topRow.AddView(_dateTimeText);
            leftPanel.AddView(topRow, new LinearLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent));

            _speedText = new TextView(this) { Text = "0", TextSize = 72f, Gravity = GravityFlags.Center };
            _speedText.SetTypeface(Typeface.SansSerif, TypefaceStyle.BoldItalic);
            _speedText.SetTextColor(Color.White);
            leftPanel.AddView(_speedText);

            var unitLabel = new TextView(this) { Text = "KM/H  •  HYUNDAI EON", TextSize = 12f, Gravity = GravityFlags.Center };
            unitLabel.SetTextColor(Color.ParseColor("#38BDF8"));
            leftPanel.AddView(unitLabel);

            var statsRow = new LinearLayout(this) { Orientation = Orientation.Horizontal };
            statsRow.SetPadding(0, 14, 0, 14);

            _odometerText = new TextView(this) { Text = $"ODO: {_totalOdometerKm:00000.0} km", TextSize = 14f, Gravity = GravityFlags.Start };
            _odometerText.SetTextColor(Color.ParseColor("#E2E8F0"));
            _odometerText.LayoutParameters = new LinearLayout.LayoutParams(0, ViewGroup.LayoutParams.WrapContent, 1f);

            _tripTimerText = new TextView(this) { Text = "TRIP: 00:00", TextSize = 14f, Gravity = GravityFlags.End };
            _tripTimerText.SetTextColor(Color.ParseColor("#E2E8F0"));
            _tripTimerText.LayoutParameters = new LinearLayout.LayoutParams(0, ViewGroup.LayoutParams.WrapContent, 1f);

            statsRow.AddView(_odometerText);
            statsRow.AddView(_tripTimerText);
            leftPanel.AddView(statsRow, new LinearLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent));

            var mediaBar = new LinearLayout(this) { Orientation = Orientation.Horizontal };
            mediaBar.SetGravity(GravityFlags.Center);
            mediaBar.SetBackgroundColor(Color.ParseColor("#1E293B"));
            mediaBar.SetPadding(8, 8, 8, 8);

            var btnApple = CreateBtn("Apple Music", "#FA243C");
            btnApple.Click += (s, e) => LaunchApp("com.apple.android.music");

            var btnPrev = CreateBtn("⏮", "#334155");
            btnPrev.Click += (s, e) => SendMediaKey(Keycode.MediaPrevious);

            var btnPlay = CreateBtn("⏯", "#0284C7");
            btnPlay.Click += (s, e) => SendMediaKey(Keycode.MediaPlayPause);

            var btnNext = CreateBtn("⏭", "#334155");
            btnNext.Click += (s, e) => SendMediaKey(Keycode.MediaNext);

            mediaBar.AddView(btnApple);
            mediaBar.AddView(btnPrev);
            mediaBar.AddView(btnPlay);
            mediaBar.AddView(btnNext);
            leftPanel.AddView(mediaBar, new LinearLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent));

            var bottomRow = new LinearLayout(this) { Orientation = Orientation.Horizontal };
            bottomRow.SetGravity(GravityFlags.Center);
            bottomRow.SetPadding(0, 12, 0, 0);

            var btnBt = CreateBtn("Bluetooth", "#1D4ED8");
            btnBt.Click += (s, e) => StartActivity(new Intent(Android.Provider.Settings.ActionBluetoothSettings));

            var btnApps = CreateBtn("All Apps", "#0F766E");
            btnApps.Click += (s, e) => ShowAllApps();

            bottomRow.AddView(btnBt);
            bottomRow.AddView(btnApps);
            leftPanel.AddView(bottomRow, new LinearLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent));

            var rightPanel = new FrameLayout(this);
            rightPanel.LayoutParameters = new LinearLayout.LayoutParams(0, ViewGroup.LayoutParams.MatchParent, 1.35f);
            rightPanel.SetBackgroundColor(Color.ParseColor("#141923"));

            _mapWebView = new WebView(this);
            _mapWebView.Settings.JavaScriptEnabled = true;
            _mapWebView.Settings.DomStorageEnabled = true;
            _mapWebView.SetWebViewClient(new WebViewClient());

            string style = (DateTime.Now.Hour >= 18 || DateTime.Now.Hour < 6) ? "night" : "main";
            _mapWebView.LoadUrl($"file:///android_asset/map.html?key={TomTomApiKey}&style={style}");

            rightPanel.AddView(_mapWebView, new FrameLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.MatchParent));

            root.AddView(leftPanel);
            root.AddView(rightPanel);
            SetContentView(root);
        }

        private Button CreateBtn(string text, string hex)
        {
            var b = new Button(this) { Text = text, TextSize = 12f };
            b.SetTextColor(Color.White);
            b.SetBackgroundColor(Color.ParseColor(hex));
            var lp = new LinearLayout.LayoutParams(ViewGroup.LayoutParams.WrapContent, ViewGroup.LayoutParams.WrapContent);
            lp.SetMargins(6, 0, 6, 0);
            b.LayoutParameters = lp;
            return b;
        }

        private void SetupLocation()
        {
            if (Build.VERSION.SdkInt >= BuildVersionCodes.M)
            {
                if (CheckSelfPermission(Android.Manifest.Permission.AccessFineLocation) != Permission.Granted)
                {
                    RequestPermissions(new[] { Android.Manifest.Permission.AccessFineLocation, Android.Manifest.Permission.AccessCoarseLocation }, 101);
                    return;
                }
            }

            _locationManager = (LocationManager?)GetSystemService(LocationService);
            _locationManager?.RequestLocationUpdates(LocationManager.GpsProvider, 1000, 1f, this);
        }

        public override void OnRequestPermissionsResult(int requestCode, string[] permissions, [GeneratedEnum] Permission[] grantResults)
        {
            base.OnRequestPermissionsResult(requestCode, permissions, grantResults);
            if (requestCode == 101 && grantResults.Length > 0 && grantResults[0] == Permission.Granted) SetupLocation();
        }

        public void OnLocationChanged(Location location)
        {
            float speedKmh = location.HasSpeed ? location.Speed * 3.6f : 0f;
            if (speedKmh < 2.0f) speedKmh = 0f;
            if (speedKmh > 140f) speedKmh = 140f;
            if (_lastLocation != null && speedKmh > 0f)
            {
                float d = _lastLocation.DistanceTo(location);
                if (d > 1f && d < 500f)
                {
                    _totalOdometerKm += d / 1000.0;
                    GetSharedPreferences("gBoiPrefs", FileCreationMode.Private)?.Edit()?.PutFloat("odometer_km", (float)_totalOdometerKm)?.Apply();
                }
            }

            _lastLocation = location;

            RunOnUiThread(() =>
            {
                if (_speedText != null) _speedText.Text = ((int)Math.Round(speedKmh)).ToString();
                if (_odometerText != null) _odometerText.Text = $"ODO: {_totalOdometerKm:00000.0} km";
                _mapWebView?.EvaluateJavascript($"if(window.updateCarPos) updateCarPos({location.Latitude}, {location.Longitude});", null);
            });
        }

        public void OnProviderDisabled(string provider) { }
        public void OnProviderEnabled(string provider) { }
        public void OnStatusChanged(string? provider, [GeneratedEnum] Availability status, Bundle? extras) { }

        private void StartClockAndRgbLoop()
        {
            _uiHandler = new Handler();
            Action? tick = null;
            tick = () =>
            {
                if (_dateTimeText != null) _dateTimeText.Text = DateTime.Now.ToString("ddd, MMM dd  hh:mm tt");
                if (_tripTimerText != null)
                {
                    var el = TimeSpan.FromMilliseconds(SystemClock.ElapsedRealtime() - _tripStartMillis);
                    _tripTimerText.Text = $"TRIP: {(int)el.TotalHours:00}:{el.Minutes:00}";
                }
                if (_badgeText != null)
                {
                    Color[] rgb = { Color.Cyan, Color.Magenta, Color.Lime, Color.Yellow, Color.DeepSkyBlue };
                    _badgeText.SetTextColor(rgb[_rgbStep % rgb.Length]);
                    _rgbStep++;
                }
                _uiHandler?.PostDelayed(tick!, 1000);
            };
            _uiHandler.Post(tick);
        }

        private void SendMediaKey(Keycode key)
        {
            var am = (AudioManager?)GetSystemService(AudioService);
            if (am == null) return;
            long t = SystemClock.UptimeMillis();
            am.DispatchMediaKeyEvent(new KeyEvent(t, t, KeyEventActions.Down, key, 0));
            am.DispatchMediaKeyEvent(new KeyEvent(t, t, KeyEventActions.Up, key, 0));
        }

        private void LaunchApp(string pkg)
        {
            var intent = PackageManager?.GetLaunchIntentForPackage(pkg);
            if (intent != null) StartActivity(intent);
            else Toast.MakeText(this, "App not installed", ToastLength.Short)?.Show();
        }

        private void ShowAllApps()
        {
            if (PackageManager == null) return;
            var mainIntent = new Intent(Intent.ActionMain, null);
            mainIntent.AddCategory(Intent.CategoryLauncher);
            var apps = PackageManager.QueryIntentActivities(mainIntent, 0).OrderBy(r => r.LoadLabel(PackageManager)).ToList();
            var names = apps.Select(r => r.LoadLabel(PackageManager)).ToArray();

            new AlertDialog.Builder(this).SetTitle("All Apps").SetItems(names, (s, args) =>
            {
                var pkg = apps[args.Which].ActivityInfo?.PackageName;
                if (!string.IsNullOrEmpty(pkg)) LaunchApp(pkg);
            }).Show();
        }
    }
}
