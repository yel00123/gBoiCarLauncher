using System;
using System.Collections.Generic;
using System.Linq;
using Android.App;
using Android.Content;
using Android.Content.PM;
using Android.Graphics;
using Android.Graphics.Drawables;
using Android.Locations;
using Android.Media;
using Android.OS;
using Android.Runtime;
using Android.Views;
using Android.Webkit;
using Android.Widget;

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
        private TextView? _speedText;
        private TextView? _odometerText;
        private TextView? _tripTimerText;
        private TextView? _dateTimeText;
        private TextView? _badgeText;
        private WebView? _mapWebView;
        private Handler? _uiHandler;

        private double _totalOdometerKm = 0.0;
        private Location? _lastLocation;
        private long _tripStartMillis;
        private int _rgbStep = 0;

        // Palitan ito ng sarili mong free TomTom API key para sa live traffic layer
        private const string TomTomApiKey = "YOUR_TOMTOM_API_KEY";

        protected override void OnCreate(Bundle? savedInstanceState)
        {
            base.OnCreate(savedInstanceState);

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
            var root = new LinearLayout(this)
            {
                Orientation = Orientation.Horizontal
            };
            root.SetBackgroundColor(Color.ParseColor("#0B0E14"));
            root.SetPadding(16, 16, 16, 16);

            // ================= LEFT PANEL: SPEEDOMETER & COCKPIT =================
            var leftPanel = new LinearLayout(this)
            {
                Orientation = Orientation.Vertical
            };
            leftPanel.SetGravity(GravityFlags.CenterHorizontal);
            var leftParams = new LinearLayout.LayoutParams(0, ViewGroup.LayoutParams.MatchParent, 1.15f);
            leftParams.SetMargins(0, 0, 12, 0);
            leftPanel.LayoutParameters = leftParams;
            leftPanel.SetBackgroundColor(Color.ParseColor("#141923"));
            leftPanel.SetPadding(16, 12, 16, 12);

            // Top bar: RGB gBoi Badge + Date/Time
            var topRow = new LinearLayout(this) { Orientation = Orientation.Horizontal };
            topRow.SetGravity(GravityFlags.CenterVertical);

            _badgeText = new TextView(this)
            {
                Text = " gBoi ",
                TextSize = 16f
            };
            _badgeText.SetTypeface(Typeface.SansSerif, TypefaceStyle.BoldItalic);
            _badgeText.SetTextColor(Color.Cyan);

            _dateTimeText = new TextView(this)
            {
                Text = DateTime.Now.ToString("ddd, MMM dd  hh:mm tt"),
                TextSize = 14f,
                Gravity = GravityFlags.End
            };
            _dateTimeText.SetTextColor(Color.LightGray);
            _dateTimeText.LayoutParameters = new LinearLayout.LayoutParams(0, ViewGroup.LayoutParams.WrapContent, 1f);

            topRow.AddView(_badgeText);
            topRow.AddView(_dateTimeText);
            leftPanel.AddView(topRow, new LinearLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent));

            // Speedometer Readout (0 - 140 km/h)
            _speedText = new TextView(this)
            {
                Text = "0",
                TextSize = 72f,
                Gravity = GravityFlags.Center
            };
            _speedText.SetTypeface(Typeface.SansSerif, TypefaceStyle.BoldItalic);
            _speedText.SetTextColor(Color.White);
            leftPanel.AddView(_speedText);

            var unitLabel = new TextView(this)
            {
                Text = "KM/H  •  HYUNDAI EON",
                TextSize = 12f,
                Gravity = GravityFlags.Center
            };
            unitLabel.SetTextColor(Color.ParseColor("#38BDF8"));
            leftPanel.AddView(unitLabel);

            // Odometer & Trip Timer Row
            var statsRow = new LinearLayout(this) { Orientation = Orientation.Horizontal };
            statsRow.SetPadding(0, 14, 0, 14);

            _odometerText = new TextView(this)
            {
                Text = $"ODO: {_totalOdometerKm:00000.0} km",
                TextSize = 14f,
                Gravity = GravityFlags.Start
            };
            _odometerText.SetTextColor(Color.ParseColor("#E2E8F0"));
            _odometerText.LayoutParameters = new LinearLayout.LayoutParams(0, ViewGroup.LayoutParams.WrapContent, 1f);

            _tripTimerText = new TextView(this)
            {
                Text = "TRIP: 00:00",
                TextSize = 14f,
                Gravity = GravityFlags.End
            };
            _tripTimerText.SetTextColor(Color.ParseColor("#E2E8F0"));
            _tripTimerText.LayoutParameters = new LinearLayout.LayoutParams(0, ViewGroup.LayoutParams.WrapContent, 1f);

            statsRow.AddView(_odometerText);
            statsRow.AddView(_tripTimerText);
            leftPanel.AddView(statsRow, new LinearLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent));

            // Media Bar (Apple Music + Prev / Play-Pause / Next)
            var mediaBar = new LinearLayout(this) { Orientation = Orientation.Horizontal };
            mediaBar.SetGravity(GravityFlags.Center);
            mediaBar.SetBackgroundColor(Color.ParseColor("#1E293B"));
            mediaBar.SetPadding(8, 8, 8, 8);

            var btnAppleMusic = CreateFlatButton("Apple Music", "#FA243C");
            btnAppleMusic.Click += (s, e) => LaunchAppByPackage("com.apple.android.music");

            var btnPrev = CreateFlatButton("⏮", "#334155");
            btnPrev.Click += (s, e) => SendMediaKey(Keycode.MediaPrevious);

            var btnPlayPause = CreateFlatButton("⏯", "#0284C7");
            btnPlayPause.Click += (s, e) => SendMediaKey(Keycode.MediaPlayPause);

            var btnNext = CreateFlatButton("⏭", "#334155");
            btnNext.Click += (s, e) => SendMediaKey(Keycode.MediaNext);

            mediaBar.AddView(btnAppleMusic);
            mediaBar.AddView(btnPrev);
            mediaBar.AddView(btnPlayPause);
            mediaBar.AddView(btnNext);
            leftPanel.AddView(mediaBar, new LinearLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent));

            // Bottom Quick Action Row: Bluetooth + All Apps
            var bottomRow = new LinearLayout(this) { Orientation = Orientation.Horizontal };
            bottomRow.SetGravity(GravityFlags.Center);
            bottomRow.SetPadding(0, 12, 0, 0);

            var btnBt = CreateFlatButton("Bluetooth", "#1D4ED8");
            btnBt.Click += (s, e) => StartActivity(new Intent(Android.Provider.Settings.ActionBluetoothSettings));

            var btnAllApps = CreateFlatButton("All Apps", "#0F766E");
            btnAllApps.Click += (s, e) => ShowAllAppsDialog();

            bottomRow.AddView(btnBt);
            bottomRow.AddView(btnAllApps);
            leftPanel.AddView(bottomRow, new LinearLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent));

            // ================= RIGHT PANEL: LIVE TRAFFIC MAP =================
            var rightPanel = new FrameLayout(this);
            var rightParams = new LinearLayout.LayoutParams(0, ViewGroup.LayoutParams.MatchParent, 1.35f);
            rightPanel.LayoutParameters = rightParams;
            rightPanel.SetBackgroundColor(Color.ParseColor("#141923"));

            _mapWebView = new WebView(this);
            _mapWebView.Settings.JavaScriptEnabled = true;
            _mapWebView.Settings.DomStorageEnabled = true;
            _mapWebView.SetWebViewClient(new WebViewClient());
            LoadLiveMapHtml();

            rightPanel.AddView(_mapWebView, new FrameLayout.LayoutParams(
                ViewGroup.LayoutParams.MatchParent,
                ViewGroup.LayoutParams.MatchParent));

            root.AddView(leftPanel);
            root.AddView(rightPanel);
            SetContentView(root);
        }

        private Button CreateFlatButton(string text, string hexColor)
        {
            var btn = new Button(this)
            {
                Text = text,
                TextSize = 12f
            };
            btn.SetTextColor(Color.White);
            btn.SetBackgroundColor(Color.ParseColor(hexColor));
            var lp = new LinearLayout.LayoutParams(ViewGroup.LayoutParams.WrapContent, ViewGroup.LayoutParams.WrapContent);
            lp.SetMargins(6, 0, 6, 0);
            btn.LayoutParameters = lp;
            return btn;
        }

        private void LoadLiveMapHtml()
        {
            bool isNight = DateTime.Now.Hour >= 18 || DateTime.Now.Hour < 6;
            string mapStyle = isNight ? "night" : "main";

            string html = $@"
<!DOCTYPE html>
<html>
<head>
<meta name='viewport' content='width=device-width, initial-scale=1.0'>
<link rel='stylesheet' href='https://unpkg.com>
<script src='https://unpkg.com'></script>
        private void LoadLiveMapHtml()
        {
            bool isNight = DateTime.Now.Hour >= 18 || DateTime.Now.Hour < 6;
            string mapStyle = isNight ? "night" : "main";

            string html = $@"
<!DOCTYPE html>
<html>
<head>
<meta name='viewport' content='width=device-width, initial-scale=1.0'>
<link rel='stylesheet' href='https://unpkg.com' />
<script src='https://unpkg.com'></script>
<style>
  html, body, #map {{ margin: 0; padding: 0; width: 100%; height: 100%; background: #0b0e14; }}
</style>
</head>
<body>
<div id='map'></div>
<script>
  var map = L.map('map', {{ zoomControl: false }}).setView([14.1792, 121.2856], 15);
  L.tileLayer('https://tomtom.com{mapStyle}/{{z}}/{{x}}/{{y}}.png?key={TomTomApiKey}', {{
    maxZoom: 19
  }}).addTo(map);
  L.tileLayer('https://tomtom.com{{z}}/{{x}}/{{y}}.png?key={TomTomApiKey}', {{
    maxZoom: 19,
    opacity: 0.85
  }}).addTo(map);
  var carMarker = L.circleMarker([14.1792, 121.2856], {{
    radius: 8,
    color: '#38bdf8',
    fillColor: '#0284c7',
    fillOpacity: 1
  }}).addTo(map);
  function updateCarPos(lat, lng) {{
    carMarker.setLatLng([lat, lng]);
    map.panTo([lat, lng]);
  }}
</script>
</body>
</html>";
            _mapWebView?.LoadDataWithBaseURL("https://localhost", html, "text/html", "UTF-8", null);
        }

        private void SetupLocation()
        {
            if (CheckSelfPermission(Android.Manifest.Permission.AccessFineLocation) != Permission.Granted)
            {
                RequestPermissions(new[] {
                    Android.Manifest.Permission.AccessFineLocation,
                    Android.Manifest.Permission.AccessCoarseLocation
                }, 101);
                return;
            }

            _locationManager = (LocationManager?)GetSystemService(LocationService);
            _locationManager?.RequestLocationUpdates(LocationManager.GpsProvider, 1000, 1f, this);
        }

        public override void OnRequestPermissionsResult(int requestCode, string[] permissions, [GeneratedEnum] Permission[] grantResults)
        {
            base.OnRequestPermissionsResult(requestCode, permissions, grantResults);
            if (requestCode == 101 && grantResults.Length > 0 && grantResults[0] == Permission.Granted)
            {
                SetupLocation();
            }
        }

        public void OnLocationChanged(Location location)
        {
            // Speed in km/h (0 - 140 scale, zero-speed lock below 2 km/h)
            float speedKmh = location.HasSpeed ? location.Speed * 3.6f : 0f;
            if (speedKmh < 2.0f) speedKmh = 0f;
            if (speedKmh > 140f) speedKmh = 140f;

            if (_lastLocation != null && speedKmh > 0f)
            {
                float distMeters = _lastLocation.DistanceTo(location);
                if (distMeters > 1f && distMeters < 500f)
                {
                    _totalOdometerKm += distMeters / 1000.0;
                    GetSharedPreferences("gBoiPrefs", FileCreationMode.Private)?
                        .Edit()?
                        .PutFloat("odometer_km", (float)_totalOdometerKm)?
                        .Apply();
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
            _uiHandler = new Handler(Looper.MainLooper!);
            Action? tick = null;
            tick = () =>
            {
                if (_dateTimeText != null)
                    _dateTimeText.Text = DateTime.Now.ToString("ddd, MMM dd  hh:mm tt");

                if (_tripTimerText != null)
                {
                    var elapsed = TimeSpan.FromMilliseconds(SystemClock.ElapsedRealtime() - _tripStartMillis);
                    _tripTimerText.Text = $"TRIP: {(int)elapsed.TotalHours:00}:{elapsed.Minutes:00}";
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
            var audioManager = (AudioManager?)GetSystemService(AudioService);
            if (audioManager == null) return;
            long eventTime = SystemClock.UptimeMillis();
            audioManager.DispatchMediaKeyEvent(new KeyEvent(eventTime, eventTime, KeyEventActions.Down, key, 0));
            audioManager.DispatchMediaKeyEvent(new KeyEvent(eventTime, eventTime, KeyEventActions.Up, key, 0));
        }

        private void LaunchAppByPackage(string packageName)
        {
            var intent = PackageManager?.GetLaunchIntentForPackage(packageName);
            if (intent != null)
            {
                StartActivity(intent);
            }
            else
            {
                Toast.MakeText(this, "App not installed on head unit", ToastLength.Short)?.Show();
            }
        }

        private void ShowAllAppsDialog()
        {
            if (PackageManager == null) return;
            var mainIntent = new Intent(Intent.ActionMain, null);
            mainIntent.AddCategory(Intent.CategoryLauncher);

            var apps = PackageManager.QueryIntentActivities(mainIntent, 0)
                .OrderBy(r => r.LoadLabel(PackageManager))
                .ToList();

            var appNames = apps.Select(r => r.LoadLabel(PackageManager)).ToArray();

            new AlertDialog.Builder(this)
                .SetTitle("All Apps")
                .SetItems(appNames, (s, args) =>
                {
                    var pkg = apps[args.Which].ActivityInfo?.PackageName;
                    if (!string.IsNullOrEmpty(pkg)) LaunchAppByPackage(pkg);
                })
                .Show();
        }
    }
}
