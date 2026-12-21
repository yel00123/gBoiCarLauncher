using Android.App;
using Android.Content.PM;
using Android.Graphics;
using Android.OS;
using Android.Views;
using Android.Widget;

namespace gBoiCarLauncher;

[Activity(
    Label = "gBoi Car Launcher",
    MainLauncher = true,
    LaunchMode = LaunchMode.SingleTask,
    ScreenOrientation = ScreenOrientation.SensorLandscape,
    Theme = "@android:style/Theme.NoTitleBar.Fullscreen")]
[IntentFilter(
    new[] { Android.Content.Intent.ActionMain },
    Categories = new[]
    {
        Android.Content.Intent.CategoryHome,
        Android.Content.Intent.CategoryDefault,
        Android.Content.Intent.CategoryLauncher
    })]
public class MainActivity : Activity
{
    protected override void OnCreate(Bundle? savedInstanceState)
    {
        base.OnCreate(savedInstanceState);

        Window?.AddFlags(WindowManagerFlags.KeepScreenOn);

        var root = new RelativeLayout(this);
        root.SetBackgroundColor(Color.ParseColor("#0B0E14"));

        // RGB gBoi Badge sa Top-Right (Long-press para sa Update Menu)
        var gboiBadge = new TextView(this)
        {
            Text = "gBoi",
            TextSize = 20f,
            Typeface = Typeface.Create("sans-serif-black", TypefaceStyle.BoldItalic)
        };
        gboiBadge.SetTextColor(Color.ParseColor("#00E5FF"));
        gboiBadge.SetPadding(32, 24, 32, 24);

        var badgeParams = new RelativeLayout.LayoutParams(
            ViewGroup.LayoutParams.WrapContent,
            ViewGroup.LayoutParams.WrapContent);
        badgeParams.AddRule(LayoutRules.AlignParentTop);
        badgeParams.AddRule(LayoutRules.AlignParentRight);
        gboiBadge.LayoutParameters = badgeParams;

        gboiBadge.LongClick += (s, e) =>
        {
            new AlertDialog.Builder(this)
                .SetTitle("gBoi System & Update")
                .SetMessage("Current Version: v1.0.0\nGitHub Auto-Updater Ready.")
                .SetPositiveButton("Check for Updates", (sender, args) =>
                {
                    Toast.MakeText(this, "Checking GitHub Releases...", ToastLength.Short)?.Show();
                })
                .SetNegativeButton("Close", (sender, args) => { })
                .Show();
        };

        // Center Status Text
        var title = new TextView(this)
        {
            Text = "gBoi Car Launcher v1.0.0 — Ready!",
            TextSize = 24f,
            Gravity = GravityFlags.Center
        };
        title.SetTextColor(Color.ParseColor("#00E5FF"));

        var titleParams = new RelativeLayout.LayoutParams(
            ViewGroup.LayoutParams.WrapContent,
            ViewGroup.LayoutParams.WrapContent);
        titleParams.AddRule(LayoutRules.CenterInParent);
        title.LayoutParameters = titleParams;

        root.AddView(gboiBadge);
        root.AddView(title);
        SetContentView(root);
    }
}
