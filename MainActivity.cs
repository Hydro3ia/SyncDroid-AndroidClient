using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Android;
using Android.App;
using Android.Content;
using Android.Content.PM;
using Android.Graphics.Drawables;
using Android.OS;
using Android.Provider;
using Android.Views;
using Android.Widget;
using AndroidX.Activity;
using AndroidX.AppCompat.App;
using AndroidX.Core.App;
using AndroidX.Core.Content;
using AndroidX.RecyclerView.Widget;
using Google.Android.Material.BottomNavigation;
using SyncDroidAndroid.Fragments;
using SyncDroidAndroid.Helpers;
using SyncDroidAndroid.Models;
using SyncDroidAndroid.Services;

namespace SyncDroidAndroid;

[Activity(
    Name = "com.syncdroid.client.MainActivity",
    Label = "@string/app_name",
    MainLauncher = true,
    Exported = true,
    LaunchMode = LaunchMode.SingleTop,
    ConfigurationChanges = ConfigChanges.Orientation | ConfigChanges.ScreenSize | ConfigChanges.ScreenLayout | ConfigChanges.KeyboardHidden | ConfigChanges.Density)]
[MetaData("com.sec.android.app.launcher.icon_theme", Value = "themeColor")]
[IntentFilter(
    new[] { Intent.ActionSend, Intent.ActionSendMultiple },
    Categories = new[] { Intent.CategoryDefault },
    DataMimeType = "*/*")]
public class MainActivity : AppCompatActivity
{
    private View? _navDrawerLayout;
    private LinearLayout? _cardConnectionPill;
    private View? _viewStatusDot;
    private TextView? _txtConnectionPill;
    private RecyclerView? _drawerRecycler;
    private DrawerNavAdapter? _drawerAdapter;
    private BottomNavigationView? _bottomNav;
    private FrameLayout? _fragmentContainer;

    private bool _syncingNavSelection;
    private int _currentTabItemId = Resource.Id.nav_mirror_sync;
    private bool _inManageDevicesSubPage;
    private ManageDevicesBackCallback? _manageDevicesBackCallback;
    private AndroidX.AppCompat.App.AlertDialog? _activeIncomingConfirmDialog;
    private TaskCompletionSource<bool>? _activeSyncDroidConfirmTcs;

    private readonly List<DrawerNavItem> _drawerItems = new();

    protected override void OnCreate(Bundle? savedInstanceState)
    {
        var settings = SettingsService.Load();
        ApplyThemeMode(settings.ThemeMode);
        Sesl6Ui.ApplyMonetIfAppropriate(this, settings.UseDynamicColor);

        base.OnCreate(savedInstanceState);
        SetContentView(Resource.Layout.activity_main);

        _navDrawerLayout = FindViewById<View>(Resource.Id.nav_drawer_layout);
        _cardConnectionPill = FindViewById<LinearLayout>(Resource.Id.card_connection_pill);
        _viewStatusDot = FindViewById<View>(Resource.Id.view_status_dot);
        _txtConnectionPill = FindViewById<TextView>(Resource.Id.txt_connection_pill);
        _drawerRecycler = FindViewById<RecyclerView>(Resource.Id.drawer_list_view);
        _bottomNav = FindViewById<BottomNavigationView>(Resource.Id.bottom_navigation);
        _fragmentContainer = FindViewById<FrameLayout>(Resource.Id.fragment_container);

        _manageDevicesBackCallback = new ManageDevicesBackCallback(this);
        OnBackPressedDispatcher.AddCallback(this, _manageDevicesBackCallback);

        SetupDrawerNavigation();

        _cardConnectionPill!.Click += (_, _) =>
        {
            SelectNavigationItem(Resource.Id.nav_companion);
            if (!Sesl6Ui.IsLargeScreenMode(_navDrawerLayout))
            {
                Sesl6Ui.SetDrawerOpen(_navDrawerLayout, false, true);
            }
        };

        _bottomNav!.ItemSelected += (_, e) =>
        {
            if (_syncingNavSelection) return;
            SelectNavigationItem(e.Item.ItemId, forceSwitch: _inManageDevicesSubPage);
        };

        CompanionNetworkService.Instance.ConfirmFirstTimeDeviceAsync = ConfirmFirstTimeSyncDroidDeviceOnUiAsync;
        SyncStateService.Instance.IncomingTransferSessionStarted += OnIncomingTransferSessionStarted;
        SyncStateService.Instance.ConfirmationResolvedFromBanner += OnConfirmationResolvedFromBanner;

        RequestNotificationPermissionIfNeeded();

        if (settings.CompanionServerEnabled && !CompanionNetworkService.Instance.IsServerRunning)
        {
            CompanionNetworkService.Instance.StartServer(settings.CompanionPort);
            StartCompanionForegroundService();
        }

        ResponsiveWindowService.Instance.RecomputeWindowMetrics(this);
        ApplyAdaptiveShellLayout(ResponsiveWindowService.Instance.CurrentState);
        ApplyNavigationLocalization();
        UpdateConnectionPillUi();

        if (savedInstanceState == null)
        {
            SelectNavigationItem(Resource.Id.nav_mirror_sync, forceSwitch: true);
        }

        HandleIncomingShareIntent(Intent);
    }

    private void SetupDrawerNavigation()
    {
        BuildDrawerItems();
        _drawerAdapter = new DrawerNavAdapter(_drawerItems, itemId =>
        {
            SelectNavigationItem(itemId, forceSwitch: _inManageDevicesSubPage);
            if (!Sesl6Ui.IsLargeScreenMode(_navDrawerLayout))
            {
                Sesl6Ui.SetDrawerOpen(_navDrawerLayout, false, true);
            }
        });
        _drawerRecycler!.SetLayoutManager(new LinearLayoutManager(this));
        _drawerRecycler.SetAdapter(_drawerAdapter);
        _drawerRecycler.SetItemAnimator(null);
        Sesl6Ui.ConfigureSeslRecyclerView(_drawerRecycler, enableGoToTop: false, fillBottom: false);
        Sesl6Ui.SetupNavRailBehavior(
            _navDrawerLayout,
            _cardConnectionPill,
            _txtConnectionPill,
            _drawerRecycler,
            Resource.Id.drawer_item_title,
            preferredWidthDp: 1200,
            minSideMarginDp: 16);

        // Quick Settings header button inside One UI Drawer
        var settingsIcon = ContextCompat.GetDrawable(this, Resource.Drawable.ic_settings);
        Sesl6Ui.SetHeaderButton(
            _navDrawerLayout,
            settingsIcon,
            LocalizationService.Instance.NavSettings,
            new Sesl6Ui.ActionClickListener(() =>
            {
                SelectNavigationItem(Resource.Id.nav_settings);
                if (!Sesl6Ui.IsLargeScreenMode(_navDrawerLayout))
                {
                    Sesl6Ui.SetDrawerOpen(_navDrawerLayout, false, true);
                }
            }));
    }

    private void BuildDrawerItems()
    {
        var loc = LocalizationService.Instance;
        _drawerItems.Clear();
        _drawerItems.Add(new DrawerNavItem(Resource.Id.nav_mirror_sync, Resource.Drawable.ic_sync, loc.NavMirrorSync));
        _drawerItems.Add(new DrawerNavItem(Resource.Id.nav_file_transfer, Resource.Drawable.ic_swap_horiz, loc.NavFileTransfer));
        _drawerItems.Add(new DrawerNavItem(Resource.Id.nav_receive, Resource.Drawable.ic_download, loc.NavReceive));
        _drawerItems.Add(new DrawerNavItem(Resource.Id.nav_companion, Resource.Drawable.ic_devices, loc.NavCompanion));
        _drawerItems.Add(new DrawerNavItem(Resource.Id.nav_settings, Resource.Drawable.ic_settings, loc.NavSettings));
    }

    protected override void OnDestroy()
    {
        SyncStateService.Instance.IncomingTransferSessionStarted -= OnIncomingTransferSessionStarted;
        SyncStateService.Instance.ConfirmationResolvedFromBanner -= OnConfirmationResolvedFromBanner;
        if (CompanionNetworkService.Instance.ConfirmFirstTimeDeviceAsync == ConfirmFirstTimeSyncDroidDeviceOnUiAsync)
        {
            CompanionNetworkService.Instance.ConfirmFirstTimeDeviceAsync = null;
        }
        base.OnDestroy();
    }

    protected override void OnStart()
    {
        base.OnStart();
        ResponsiveWindowService.Instance.WindowStateChanged += ApplyAdaptiveShellLayout;
        ResponsiveWindowService.Instance.StartTracking(this);
        ApplyAdaptiveShellLayout(ResponsiveWindowService.Instance.CurrentState);
        RestartReceiverIfAutoClosed();
    }

    protected override void OnStop()
    {
        ResponsiveWindowService.Instance.WindowStateChanged -= ApplyAdaptiveShellLayout;
        ResponsiveWindowService.Instance.StopTracking();
        AutoCloseReceiverIfEnabled();
        base.OnStop();
    }

    private void AutoCloseReceiverIfEnabled()
    {
        try
        {
            var settings = SettingsService.Load();
            if (!settings.AutoCloseReceiverOnLeave) return;
            if (SyncStateService.Instance.IsBusy) return;
            if (!CompanionNetworkService.Instance.IsServerRunning && !LocalSendService.Instance.IsRunning)
                return;

            SyncStateService.Instance.ReceiverStoppedByAutoClose = true;
            CompanionNetworkService.Instance.DisconnectFromPc();
            CompanionNetworkService.Instance.StopServer();
            StopCompanionForegroundService();
            SyncStateService.Instance.AddLog("Receiver auto-closed (app left foreground).");
        }
        catch { }
    }

    private void RestartReceiverIfAutoClosed()
    {
        if (!SyncStateService.Instance.ReceiverStoppedByAutoClose) return;
        SyncStateService.Instance.ReceiverStoppedByAutoClose = false;

        try
        {
            var settings = SettingsService.Load();
            if (settings.CompanionServerEnabled && !CompanionNetworkService.Instance.IsServerRunning)
            {
                CompanionNetworkService.Instance.StartServer(settings.CompanionPort);
                StartCompanionForegroundService();
                SyncStateService.Instance.AddLog("Receiver restarted (app returned to foreground).");
            }
        }
        catch { }
    }

    public override void OnConfigurationChanged(Android.Content.Res.Configuration newConfig)
    {
        base.OnConfigurationChanged(newConfig);
        var state = ResponsiveWindowService.Instance.RecomputeWindowMetrics(this);
        ApplyAdaptiveShellLayout(state);
    }

    protected override void OnNewIntent(Intent? intent)
    {
        base.OnNewIntent(intent);
        HandleIncomingShareIntent(intent);
    }

    protected override void OnResume()
    {
        base.OnResume();
        CompanionNetworkService.Instance.ConnectionStateChanged += UpdateConnectionPillUi;
        LocalizationService.Instance.LanguageChanged += OnLanguageChanged;
        CompanionNetworkService.Instance.ConfirmFirstTimeDeviceAsync = ConfirmFirstTimeSyncDroidDeviceOnUiAsync;
        UpdateConnectionPillUi();
    }

    protected override void OnPause()
    {
        CompanionNetworkService.Instance.ConnectionStateChanged -= UpdateConnectionPillUi;
        LocalizationService.Instance.LanguageChanged -= OnLanguageChanged;
        base.OnPause();
    }

    private void OnIncomingTransferSessionStarted(IncomingTransferSessionEventArgs args)
    {
        RunOnUiThread(() =>
        {
            SelectNavigationItem(Resource.Id.nav_receive, forceSwitch: true);

            if (args.RequiresConfirmation &&
                args.ConfirmationTcs != null &&
                string.Equals(args.Protocol, "LocalSend", StringComparison.OrdinalIgnoreCase))
            {
                ShowLocalSendReceiveConfirmDialog(args);
            }
        });
    }

    private void OnConfirmationResolvedFromBanner()
    {
        RunOnUiThread(() =>
        {
            try
            {
                _activeIncomingConfirmDialog?.Dismiss();
                _activeIncomingConfirmDialog = null;
            }
            catch { }

            if (_activeSyncDroidConfirmTcs != null && !_activeSyncDroidConfirmTcs.Task.IsCompleted)
            {
                var status = SyncStateService.Instance.ReceiveStatusText;
                bool accepted = status != LocalizationService.Instance.ReceiveStatusDeclined;
                _activeSyncDroidConfirmTcs.TrySetResult(accepted);
            }
        });
    }

    private void ShowLocalSendReceiveConfirmDialog(IncomingTransferSessionEventArgs args)
    {
        if (IsFinishing || IsDestroyed || args.ConfirmationTcs == null || args.ConfirmationTcs.Task.IsCompleted)
            return;

        try
        {
            _activeIncomingConfirmDialog?.Dismiss();
        }
        catch { }

        var loc = LocalizationService.Instance;
        var previewLines = args.Files
            .Take(12)
            .Select(f => $"• {f.FileName} ({f.SizeDisplay})")
            .ToList();
        if (args.Files.Count > 12)
        {
            previewLines.Add($"... (+{args.Files.Count - 12} more)");
        }
        string filePreviewText = string.Join("\n", previewLines);

        string msg = string.Format(
            loc.FirstTimeLocalSendReceiveMessage,
            args.SenderName,
            args.SenderIp,
            args.Files.Count,
            filePreviewText);

        var builder = new AndroidX.AppCompat.App.AlertDialog.Builder(this);
        builder.SetTitle(loc.FirstTimeLocalSendReceiveTitle);
        builder.SetMessage(msg);
        builder.SetCancelable(true);
        builder.SetPositiveButton(loc.ConfirmAcceptButton, (_, _) =>
        {
            if (!args.ConfirmationTcs.Task.IsCompleted)
            {
                SyncStateService.Instance.SyncConfirmationDecision(accepted: true);
            }
        });
        builder.SetNegativeButton(loc.ConfirmRejectButton, (_, _) =>
        {
            if (!args.ConfirmationTcs.Task.IsCompleted)
            {
                SyncStateService.Instance.SyncConfirmationDecision(accepted: false);
            }
        });

        _activeIncomingConfirmDialog = builder.Show();
    }

    private Task<bool> ConfirmFirstTimeSyncDroidDeviceOnUiAsync(string deviceName, string ipOrEndpoint)
    {
        var tcs = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        _activeSyncDroidConfirmTcs = tcs;

        RunOnUiThread(() =>
        {
            if (IsFinishing || IsDestroyed)
            {
                tcs.TrySetResult(true);
                return;
            }

            try
            {
                _activeIncomingConfirmDialog?.Dismiss();
            }
            catch { }

            var loc = LocalizationService.Instance;
            var builder = new AndroidX.AppCompat.App.AlertDialog.Builder(this);
            builder.SetTitle(loc.FirstTimeConnectDialogTitle);
            builder.SetMessage(string.Format(loc.FirstTimeSyncDroidConnectMessage, deviceName, ipOrEndpoint));
            builder.SetCancelable(false);
            builder.SetPositiveButton(loc.ConfirmAcceptButton, (_, _) =>
            {
                tcs.TrySetResult(true);
            });
            builder.SetNegativeButton(loc.ConfirmRejectButton, (_, _) =>
            {
                tcs.TrySetResult(false);
            });

            _activeIncomingConfirmDialog = builder.Show();
        });

        return tcs.Task;
    }

    public void ShowManageDevicesFragment()
    {
        _inManageDevicesSubPage = true;
        if (_manageDevicesBackCallback != null) _manageDevicesBackCallback.Enabled = true;

        var loc = LocalizationService.Instance;
        Sesl6Ui.SetTitle(_navDrawerLayout, loc.ManageDevicesPageTitle);
        Sesl6Ui.SetNavigationAsBack(_navDrawerLayout, true, new Sesl6Ui.ActionClickListener(ShowSettingsFragment));

        SupportFragmentManager
            .BeginTransaction()
            .Replace(Resource.Id.fragment_container, new ManageDevicesFragment())
            .CommitAllowingStateLoss();
    }

    public void ShowSettingsFragment()
    {
        _inManageDevicesSubPage = false;
        if (_manageDevicesBackCallback != null) _manageDevicesBackCallback.Enabled = false;
        Sesl6Ui.SetNavigationAsBack(_navDrawerLayout, false);
        SelectNavigationItem(Resource.Id.nav_settings, forceSwitch: true);
    }

    public void SelectNavigationItem(int itemId, bool forceSwitch = false)
    {
        bool changed = _currentTabItemId != itemId || forceSwitch || _inManageDevicesSubPage;
        _currentTabItemId = itemId;
        _inManageDevicesSubPage = false;
        if (_manageDevicesBackCallback != null) _manageDevicesBackCallback.Enabled = false;
        Sesl6Ui.SetNavigationAsBack(_navDrawerLayout, false);

        _syncingNavSelection = true;
        if (_bottomNav != null && _bottomNav.SelectedItemId != itemId)
        {
            _bottomNav.SelectedItemId = itemId;
        }
        _drawerAdapter?.SetSelectedItemId(itemId);
        _syncingNavSelection = false;

        UpdateAppBarTitleForCurrentTab();

        if (changed)
        {
            SwitchTab(itemId);
        }
    }

    private void UpdateAppBarTitleForCurrentTab()
    {
        var loc = LocalizationService.Instance;
        if (_inManageDevicesSubPage)
        {
            Sesl6Ui.SetTitle(_navDrawerLayout, loc.ManageDevicesPageTitle);
            return;
        }

        string tabTitle = _currentTabItemId switch
        {
            Resource.Id.nav_file_transfer => loc.NavFileTransfer,
            Resource.Id.nav_receive => loc.NavReceive,
            Resource.Id.nav_companion => loc.NavCompanion,
            Resource.Id.nav_settings => loc.NavSettings,
            _ => loc.NavMirrorSync
        };

        Sesl6Ui.SetTitle(_navDrawerLayout, tabTitle, tabTitle);
    }

    private void ApplyAdaptiveShellLayout(AdaptiveWindowState state)
    {
        if (_bottomNav == null) return;
        bool isLargeScreen = Sesl6Ui.IsLargeScreenMode(_navDrawerLayout) || state.UseNavigationRail;
        _bottomNav.Visibility = isLargeScreen ? ViewStates.Gone : ViewStates.Visible;
    }

    private void SwitchTab(int itemId)
    {
        AndroidX.Fragment.App.Fragment fragment = itemId switch
        {
            Resource.Id.nav_file_transfer => new FileTransferFragment(),
            Resource.Id.nav_receive => new ReceiveFragment(),
            Resource.Id.nav_companion => new CompanionFragment(),
            Resource.Id.nav_settings => new SettingsFragment(),
            _ => new MirrorSyncFragment()
        };

        SupportFragmentManager
            .BeginTransaction()
            .Replace(Resource.Id.fragment_container, fragment)
            .CommitAllowingStateLoss();
    }

    public static void ApplyThemeMode(string themeMode)
    {
        int nightMode = themeMode switch
        {
            "Light" => AppCompatDelegate.ModeNightNo,
            "Dark" => AppCompatDelegate.ModeNightYes,
            _ => AppCompatDelegate.ModeNightFollowSystem
        };
        AppCompatDelegate.DefaultNightMode = nightMode;
    }

    public static bool HasAllFilesAccessPermission()
    {
        if (OperatingSystem.IsAndroidVersionAtLeast(30))
        {
            return Android.OS.Environment.IsExternalStorageManager;
        }
        return true;
    }

    public void RequestAllFilesAccessPermission()
    {
        if (OperatingSystem.IsAndroidVersionAtLeast(30))
        {
            try
            {
                var intent = new Intent(Settings.ActionManageAppAllFilesAccessPermission);
                intent.SetData(Android.Net.Uri.Parse($"package:{PackageName}"));
                StartActivity(intent);
            }
            catch
            {
                var intent = new Intent(Settings.ActionManageAllFilesAccessPermission);
                StartActivity(intent);
            }
        }
        else
        {
            ActivityCompat.RequestPermissions(
                this,
                new[] { Manifest.Permission.ReadExternalStorage, Manifest.Permission.WriteExternalStorage },
                1001);
        }
    }

    private void RequestNotificationPermissionIfNeeded()
    {
        if (OperatingSystem.IsAndroidVersionAtLeast(33))
        {
            if (ContextCompat.CheckSelfPermission(this, Manifest.Permission.PostNotifications) != Permission.Granted)
            {
                ActivityCompat.RequestPermissions(this, new[] { Manifest.Permission.PostNotifications }, 1002);
            }
        }
    }

    public void StartCompanionForegroundService()
    {
        try
        {
            var intent = new Intent(this, typeof(SyncForegroundService));
            intent.SetAction(SyncForegroundService.ActionStartService);
            StartForegroundService(intent);
        }
        catch { }
    }

    public void StopCompanionForegroundService()
    {
        try
        {
            var intent = new Intent(this, typeof(SyncForegroundService));
            intent.SetAction(SyncForegroundService.ActionStopService);
            StartService(intent);
        }
        catch { }
    }

    private void HandleIncomingShareIntent(Intent? intent)
    {
        if (intent == null) return;
        string? action = intent.Action;
        if (action != Intent.ActionSend && action != Intent.ActionSendMultiple) return;

        try
        {
            var uris = new List<Android.Net.Uri>();

            if (action == Intent.ActionSend)
            {
                var uri = (Android.Net.Uri?)intent.GetParcelableExtra(Intent.ExtraStream);
                if (uri != null) uris.Add(uri);
            }
            else if (action == Intent.ActionSendMultiple)
            {
                var uriList = intent.GetParcelableArrayListExtra(Intent.ExtraStream);
                if (uriList != null)
                {
                    foreach (var item in uriList)
                    {
                        if (item is Android.Net.Uri uri) uris.Add(uri);
                    }
                }
            }

            var clipData = intent.ClipData;
            if (clipData != null)
            {
                for (int i = 0; i < clipData.ItemCount; i++)
                {
                    var uri = clipData.GetItemAt(i)?.Uri;
                    if (uri != null && !uris.Contains(uri)) uris.Add(uri);
                }
            }

            if (uris.Count == 0 && intent.Data != null)
            {
                uris.Add(intent.Data);
            }

            foreach (var uri in uris)
            {
                ImportSharedUriToQueue(uri);
            }

            SelectNavigationItem(Resource.Id.nav_file_transfer);
        }
        catch (Exception ex)
        {
            SyncStateService.Instance.AddLog($"Failed to import shared file: {ex.Message}");
        }
    }

    private void ImportSharedUriToQueue(Android.Net.Uri uri)
    {
        if (uri.Scheme == "file" && !string.IsNullOrEmpty(uri.Path))
        {
            var fi = new FileInfo(uri.Path);
            if (fi.Exists)
            {
                SyncStateService.Instance.AddToQueue(new TransferQueueItem
                {
                    FullPath = fi.FullName,
                    DisplayName = fi.Name,
                    Size = fi.Length,
                    IsDirectory = false
                });
                return;
            }
        }

        string fileName = $"shared_{DateTime.Now:yyyyMMdd_HHmmss}";
        var cursor = ContentResolver?.Query(uri, null, null, null, null);
        if (cursor != null)
        {
            using (cursor)
            {
                int nameIndex = cursor.GetColumnIndex(IOpenableColumns.DisplayName);
                if (nameIndex >= 0 && cursor.MoveToFirst())
                {
                    fileName = cursor.GetString(nameIndex) ?? fileName;
                }
            }
        }

        string cacheDir = Path.Combine(CacheDir!.AbsolutePath, "shared_outgoing");
        Directory.CreateDirectory(cacheDir);
        string localCopyPath = Path.Combine(cacheDir, fileName);

        using (var inStream = ContentResolver!.OpenInputStream(uri))
        using (var outStream = File.Create(localCopyPath))
        {
            inStream?.CopyTo(outStream);
        }

        var copyInfo = new FileInfo(localCopyPath);
        SyncStateService.Instance.AddToQueue(new TransferQueueItem
        {
            FullPath = copyInfo.FullName,
            DisplayName = fileName,
            Size = copyInfo.Length,
            IsDirectory = false
        });
    }

    private void UpdateConnectionPillUi()
    {
        var net = CompanionNetworkService.Instance;
        var loc = LocalizationService.Instance;

        if (_viewStatusDot?.Background is GradientDrawable gd)
        {
            int colorRes = net.ConnectedPeer != null
                ? Resource.Color.status_online
                : (net.IsServerRunning ? Resource.Color.folder_amber : Resource.Color.status_offline);
            gd.SetColor(ContextCompat.GetColor(this, colorRes));
        }

        string statusText;
        if (net.ConnectedPeer != null)
        {
            string badge = net.ConnectedPeer.ProtocolType == PeerProtocolType.LocalSend ? "[LocalSend] " : "";
            statusText = $"{loc.ConnectedToPcPrefix}{badge}{net.ConnectedPeer.DeviceName}";
        }
        else if (net.IsServerRunning)
        {
            statusText = $"{loc.ServerListeningPill} :{net.ListeningPort}";
        }
        else
        {
            statusText = loc.NoPcConnectedPill;
        }

        if (_txtConnectionPill != null) _txtConnectionPill.Text = statusText;
        Sesl6Ui.SetSubtitle(_navDrawerLayout, statusText);
    }

    private void OnLanguageChanged(object? sender, EventArgs e)
    {
        ApplyNavigationLocalization();
        UpdateConnectionPillUi();
    }

    private void ApplyNavigationLocalization()
    {
        var loc = LocalizationService.Instance;

        BuildDrawerItems();
        _drawerAdapter?.NotifyDataSetChanged();

        if (_bottomNav != null)
        {
            var menu = _bottomNav.Menu;
            menu.FindItem(Resource.Id.nav_mirror_sync)?.SetTitle(loc.NavMirrorSync);
            menu.FindItem(Resource.Id.nav_file_transfer)?.SetTitle(loc.NavFileTransfer);
            menu.FindItem(Resource.Id.nav_receive)?.SetTitle(loc.NavReceive);
            menu.FindItem(Resource.Id.nav_companion)?.SetTitle(loc.NavCompanion);
            menu.FindItem(Resource.Id.nav_settings)?.SetTitle(loc.NavSettings);
        }

        UpdateAppBarTitleForCurrentTab();
    }

    private sealed class ManageDevicesBackCallback : OnBackPressedCallback
    {
        private readonly MainActivity _activity;

        public ManageDevicesBackCallback(MainActivity activity) : base(false)
        {
            _activity = activity;
        }

        public override void HandleOnBackPressed()
        {
            _activity.ShowSettingsFragment();
        }
    }

    private sealed record DrawerNavItem(int ItemId, int IconResId, string Title);

    private sealed class DrawerNavAdapter : RecyclerView.Adapter
    {
        private readonly List<DrawerNavItem> _items;
        private readonly Action<int> _onSelect;
        private int _selectedId = Resource.Id.nav_mirror_sync;

        public DrawerNavAdapter(List<DrawerNavItem> items, Action<int> onSelect)
        {
            _items = items;
            _onSelect = onSelect;
        }

        public void SetSelectedItemId(int itemId)
        {
            if (_selectedId == itemId) return;
            _selectedId = itemId;
            NotifyDataSetChanged();
        }

        public override int ItemCount => _items.Count;

        public override RecyclerView.ViewHolder OnCreateViewHolder(ViewGroup parent, int viewType)
        {
            var v = LayoutInflater.From(parent.Context)!.Inflate(Resource.Layout.item_drawer_nav, parent, false)!;
            return new NavViewHolder(v);
        }

        public override void OnBindViewHolder(RecyclerView.ViewHolder holder, int position)
        {
            var vh = (NavViewHolder)holder;
            var item = _items[position];
            bool selected = item.ItemId == _selectedId;

            vh.Icon.SetImageResource(item.IconResId);
            vh.Title.Text = item.Title;
            vh.Title.SetTypeface(null, selected ? Android.Graphics.TypefaceStyle.Bold : Android.Graphics.TypefaceStyle.Normal);
            vh.Root.Selected = selected;

            vh.Root.Click -= vh.CurrentClick;
            vh.CurrentClick = (_, _) => _onSelect(item.ItemId);
            vh.Root.Click += vh.CurrentClick;
        }

        private sealed class NavViewHolder : RecyclerView.ViewHolder
        {
            public View Root { get; }
            public ImageView Icon { get; }
            public TextView Title { get; }
            public EventHandler? CurrentClick { get; set; }

            public NavViewHolder(View itemView) : base(itemView)
            {
                Root = itemView.FindViewById<View>(Resource.Id.drawer_item_root)!;
                Icon = itemView.FindViewById<ImageView>(Resource.Id.drawer_item_icon)!;
                Title = itemView.FindViewById<TextView>(Resource.Id.drawer_item_title)!;
            }
        }
    }
}
