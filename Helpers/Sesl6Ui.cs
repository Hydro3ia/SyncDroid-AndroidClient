using System;
using Android.App;
using Android.Graphics.Drawables;
using Android.Runtime;
using Android.Views;
using AndroidX.RecyclerView.Widget;

namespace SyncDroidAndroid.Helpers;

/// <summary>
/// Thin JNI wrapper over com.syncdroid.client.Sesl6Bridge for One UI 6 (oneui-design / SESL6) layouts.
/// </summary>
public static class Sesl6Ui
{
    private const string BridgeClassName = "com/syncdroid/client/Sesl6Bridge";
    private static IntPtr _bridgeClass = IntPtr.Zero;

    private static IntPtr GetBridgeClass()
    {
        if (_bridgeClass == IntPtr.Zero)
        {
            _bridgeClass = JNIEnv.FindClass(BridgeClassName);
        }
        return _bridgeClass;
    }

    public static void SetTitle(View? navDrawerLayout, string expandedTitle, string? collapsedTitle = null)
    {
        if (navDrawerLayout == null) return;
        IntPtr cls = GetBridgeClass();
        IntPtr method = JNIEnv.GetStaticMethodID(cls, "setTitle", "(Landroid/view/View;Ljava/lang/CharSequence;Ljava/lang/CharSequence;)V");
        IntPtr jExp = JNIEnv.NewString(expandedTitle);
        IntPtr jCol = JNIEnv.NewString(collapsedTitle ?? expandedTitle);
        try
        {
            JNIEnv.CallStaticVoidMethod(cls, method, new JValue(navDrawerLayout), new JValue(jExp), new JValue(jCol));
        }
        finally
        {
            JNIEnv.DeleteLocalRef(jExp);
            JNIEnv.DeleteLocalRef(jCol);
        }
    }

    public static void SetSubtitle(View? navDrawerLayout, string? subtitle)
    {
        if (navDrawerLayout == null) return;
        IntPtr cls = GetBridgeClass();
        IntPtr method = JNIEnv.GetStaticMethodID(cls, "setSubtitle", "(Landroid/view/View;Ljava/lang/CharSequence;)V");
        IntPtr jSub = subtitle != null ? JNIEnv.NewString(subtitle) : IntPtr.Zero;
        try
        {
            JNIEnv.CallStaticVoidMethod(cls, method, new JValue(navDrawerLayout), new JValue(jSub));
        }
        finally
        {
            if (jSub != IntPtr.Zero) JNIEnv.DeleteLocalRef(jSub);
        }
    }

    public static void SetExpanded(View? navDrawerLayout, bool expanded, bool animate = false)
    {
        if (navDrawerLayout == null) return;
        IntPtr cls = GetBridgeClass();
        IntPtr method = JNIEnv.GetStaticMethodID(cls, "setExpanded", "(Landroid/view/View;ZZ)V");
        JNIEnv.CallStaticVoidMethod(cls, method, new JValue(navDrawerLayout), new JValue(expanded), new JValue(animate));
    }

    public static void SetNavigationAsBack(View? navDrawerLayout, bool asBack, View.IOnClickListener? listener = null)
    {
        if (navDrawerLayout == null) return;
        IntPtr cls = GetBridgeClass();
        IntPtr method = JNIEnv.GetStaticMethodID(cls, "setNavigationAsBack", "(Landroid/view/View;ZLandroid/view/View$OnClickListener;)V");
        JNIEnv.CallStaticVoidMethod(
            cls,
            method,
            new JValue(navDrawerLayout),
            new JValue(asBack),
            listener != null ? new JValue(listener) : new JValue(IntPtr.Zero));
    }

    public static bool IsLargeScreenMode(View? navDrawerLayout)
    {
        if (navDrawerLayout == null) return false;
        IntPtr cls = GetBridgeClass();
        IntPtr method = JNIEnv.GetStaticMethodID(cls, "isLargeScreenMode", "(Landroid/view/View;)Z");
        return JNIEnv.CallStaticBooleanMethod(cls, method, new JValue(navDrawerLayout));
    }

    public static void SetDrawerOpen(View? navDrawerLayout, bool open, bool animate = true)
    {
        if (navDrawerLayout == null) return;
        IntPtr cls = GetBridgeClass();
        IntPtr method = JNIEnv.GetStaticMethodID(cls, "setDrawerOpen", "(Landroid/view/View;ZZ)V");
        JNIEnv.CallStaticVoidMethod(cls, method, new JValue(navDrawerLayout), new JValue(open), new JValue(animate));
    }

    public static void SetHeaderButton(View? navDrawerLayout, Drawable? icon, string tooltip, View.IOnClickListener? listener)
    {
        if (navDrawerLayout == null) return;
        IntPtr cls = GetBridgeClass();
        IntPtr method = JNIEnv.GetStaticMethodID(cls, "setHeaderButton", "(Landroid/view/View;Landroid/graphics/drawable/Drawable;Ljava/lang/CharSequence;Landroid/view/View$OnClickListener;)V");
        IntPtr jTip = JNIEnv.NewString(tooltip);
        try
        {
            JNIEnv.CallStaticVoidMethod(
                cls,
                method,
                new JValue(navDrawerLayout),
                icon != null ? new JValue(icon) : new JValue(IntPtr.Zero),
                new JValue(jTip),
                listener != null ? new JValue(listener) : new JValue(IntPtr.Zero));
        }
        finally
        {
            JNIEnv.DeleteLocalRef(jTip);
        }
    }

    public static AndroidX.AppCompat.Widget.Toolbar? GetToolbar(View? navDrawerLayout)
    {
        if (navDrawerLayout == null) return null;
        IntPtr cls = GetBridgeClass();
        IntPtr method = JNIEnv.GetStaticMethodID(cls, "getToolbar", "(Landroid/view/View;)Landroidx/appcompat/widget/Toolbar;");
        IntPtr ptr = JNIEnv.CallStaticObjectMethod(cls, method, new JValue(navDrawerLayout));
        return Java.Lang.Object.GetObject<AndroidX.AppCompat.Widget.Toolbar>(ptr, JniHandleOwnership.TransferLocalRef);
    }

    public static void ConfigureSeslRecyclerView(RecyclerView? rv, bool enableGoToTop = false, bool fillBottom = false)
    {
        if (rv == null) return;
        IntPtr cls = GetBridgeClass();
        IntPtr method = JNIEnv.GetStaticMethodID(cls, "setRecyclerSeslScrollEffects", "(Landroidx/recyclerview/widget/RecyclerView;ZZ)V");
        JNIEnv.CallStaticVoidMethod(cls, method, new JValue(rv), new JValue(enableGoToTop), new JValue(fillBottom));
    }

    public static void SetupNavRailBehavior(
        View? navDrawerLayout,
        View? connectionPill,
        View? connectionPillText,
        RecyclerView? drawerRecycler,
        int drawerItemTitleId,
        int preferredWidthDp = 1200,
        int minSideMarginDp = 16)
    {
        if (navDrawerLayout == null) return;
        IntPtr cls = GetBridgeClass();
        IntPtr method = JNIEnv.GetStaticMethodID(
            cls,
            "setupNavRailBehavior",
            "(Landroid/view/View;Landroid/view/View;Landroid/view/View;Landroidx/recyclerview/widget/RecyclerView;III)V");
        JNIEnv.CallStaticVoidMethod(
            cls,
            method,
            new JValue(navDrawerLayout),
            connectionPill != null ? new JValue(connectionPill) : new JValue(IntPtr.Zero),
            connectionPillText != null ? new JValue(connectionPillText) : new JValue(IntPtr.Zero),
            drawerRecycler != null ? new JValue(drawerRecycler) : new JValue(IntPtr.Zero),
            new JValue(drawerItemTitleId),
            new JValue(preferredWidthDp),
            new JValue(minSideMarginDp));
    }

    public static void ApplyMonetIfAppropriate(Activity activity, bool useDynamicColor)
    {
        IntPtr cls = GetBridgeClass();
        IntPtr method = JNIEnv.GetStaticMethodID(cls, "applyMonetIfAppropriate", "(Landroid/app/Activity;Z)V");
        JNIEnv.CallStaticVoidMethod(cls, method, new JValue(activity), new JValue(useDynamicColor));
    }

    public static bool IsSamsungOneUi()
    {
        IntPtr cls = GetBridgeClass();
        IntPtr method = JNIEnv.GetStaticMethodID(cls, "isSamsungOneUi", "()Z");
        return JNIEnv.CallStaticBooleanMethod(cls, method);
    }

    public sealed class ActionClickListener : Java.Lang.Object, View.IOnClickListener
    {
        private readonly Action _action;
        public ActionClickListener(Action action) => _action = action;
        public void OnClick(View? v) => _action();
    }
}
