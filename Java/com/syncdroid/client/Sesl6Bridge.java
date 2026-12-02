package com.syncdroid.client;

import android.app.Activity;
import android.content.Context;
import android.graphics.drawable.Drawable;
import android.os.Build;
import android.util.TypedValue;
import android.view.View;
import android.view.ViewGroup;
import android.widget.TextView;
import androidx.annotation.NonNull;
import androidx.appcompat.widget.Toolbar;
import androidx.recyclerview.widget.RecyclerView;
import dev.oneuiproject.oneui.layout.DrawerLayout;
import dev.oneuiproject.oneui.layout.NavDrawerLayout;
import dev.oneuiproject.oneui.layout.ToolbarLayout;

public final class Sesl6Bridge {
    private Sesl6Bridge() {
    }

    public static void setTitle(View view, CharSequence expandedTitle, CharSequence collapsedTitle) {
        if (view instanceof ToolbarLayout) {
            ((ToolbarLayout) view).setTitle(expandedTitle, collapsedTitle);
        }
    }

    public static void setSubtitle(View view, CharSequence subtitle) {
        if (view instanceof ToolbarLayout) {
            ((ToolbarLayout) view).setSubtitle(subtitle);
        }
    }

    public static void setExpanded(View view, boolean expanded, boolean animate) {
        if (view instanceof ToolbarLayout) {
            ((ToolbarLayout) view).setExpanded(expanded, animate);
        }
    }

    public static void setNavigationAsBack(View view, boolean asBack, View.OnClickListener listener) {
        if (view instanceof ToolbarLayout) {
            ToolbarLayout layout = (ToolbarLayout) view;
            layout.setShowNavigationButtonAsBack(asBack);
            if (asBack) {
                layout.setNavigationButtonOnClickListener(listener);
            } else {
                layout.setNavigationButtonOnClickListener(null);
            }
        }
    }

    public static boolean isLargeScreenMode(View view) {
        if (view instanceof NavDrawerLayout) {
            return ((NavDrawerLayout) view).isLargeScreenMode();
        }
        return false;
    }

    public static void setDrawerOpen(View view, boolean open, boolean animate) {
        if (view instanceof DrawerLayout) {
            ((DrawerLayout) view).setDrawerOpen(open, animate);
        }
    }

    public static void setHeaderButton(View view, Drawable icon, CharSequence tooltip, View.OnClickListener listener) {
        if (view instanceof DrawerLayout) {
            DrawerLayout dl = (DrawerLayout) view;
            dl.setHeaderButtonIcon(icon, null);
            dl.setHeaderButtonTooltip(tooltip);
            dl.setHeaderButtonOnClickListener(listener);
        }
    }

    public static Toolbar getToolbar(View view) {
        if (view instanceof ToolbarLayout) {
            return ((ToolbarLayout) view).getToolbar();
        }
        return null;
    }

    public static void setRecyclerSeslScrollEffects(RecyclerView rv, boolean enableGoToTop) {
        setRecyclerSeslScrollEffects(rv, enableGoToTop, false);
    }

    public static void setRecyclerSeslScrollEffects(RecyclerView rv, boolean enableGoToTop, boolean fillBottom) {
        if (rv == null) return;
        try {
            rv.seslSetFillBottomEnabled(fillBottom);
            rv.seslSetLastRoundedCorner(fillBottom);
            rv.seslSetGoToTopEnabled(enableGoToTop);
        } catch (Throwable ignored) {
        }
    }

    private static int dpToPx(View view, float dp) {
        return Math.round(TypedValue.applyDimension(
                TypedValue.COMPLEX_UNIT_DIP, dp, view.getResources().getDisplayMetrics()));
    }

    private static void applyRailItemOffset(View itemView, int titleViewId, float offset, int collapsedWidthPx) {
        if (itemView == null) return;
        View title = titleViewId != 0 ? itemView.findViewById(titleViewId) : null;
        if (title != null) {
            title.setAlpha(offset);
        }
        Drawable bg = itemView.getBackground();
        if (bg != null) {
            bg.setAlpha(offset == 0f ? 255 : Math.max((int) (255 * offset), 64));
        }
        ViewGroup.LayoutParams lp = itemView.getLayoutParams();
        if (lp != null) {
            int targetWidth = (offset == 0f) ? collapsedWidthPx : ViewGroup.LayoutParams.MATCH_PARENT;
            if (lp.width != targetWidth) {
                lp.width = targetWidth;
                itemView.setLayoutParams(lp);
            }
        }
    }

    /**
     * Configures One UI 6 tablet NavRail content width and smooth label/pill collapse behavior
     * matching Samsung One UI guidelines (46dp icon pills when collapsed, full width when expanded).
     */
    public static void setupNavRailBehavior(
            View navDrawerView,
            final View connectionPill,
            final View connectionPillText,
            final RecyclerView drawerRecycler,
            final int drawerItemTitleId,
            int preferredWidthDp,
            int minSideMarginDp) {
        if (!(navDrawerView instanceof NavDrawerLayout)) return;
        final NavDrawerLayout navLayout = (NavDrawerLayout) navDrawerView;

        try {
            if (preferredWidthDp > 0) {
                navLayout.setNavRailContentPreferredWidth(dpToPx(navLayout, preferredWidthDp));
            }
            if (minSideMarginDp >= 0) {
                navLayout.setNavRailContentMinSideMargin(dpToPx(navLayout, minSideMarginDp));
            }
        } catch (Throwable ignored) {
        }

        final int collapsedWidthPx = dpToPx(navLayout, 46f);

        final Runnable applyAll = new Runnable() {
            @Override
            public void run() {
                float offset = navLayout.isLargeScreenMode() ? navLayout.getDrawerOffset() : 1f;
                if (connectionPill != null) {
                    if (connectionPillText != null) {
                        connectionPillText.setAlpha(offset);
                    }
                    ViewGroup.LayoutParams lp = connectionPill.getLayoutParams();
                    if (lp != null) {
                        int targetWidth = (offset == 0f) ? collapsedWidthPx : ViewGroup.LayoutParams.MATCH_PARENT;
                        if (lp.width != targetWidth) {
                            lp.width = targetWidth;
                            connectionPill.setLayoutParams(lp);
                        }
                    }
                }
                if (drawerRecycler != null) {
                    int count = drawerRecycler.getChildCount();
                    for (int i = 0; i < count; i++) {
                        applyRailItemOffset(drawerRecycler.getChildAt(i), drawerItemTitleId, offset, collapsedWidthPx);
                    }
                }
            }
        };

        final Runnable offsetRunner = new Runnable() {
            @Override
            public void run() {
                applyAll.run();
                navLayout.postDelayed(this, 10);
            }
        };

        if (drawerRecycler != null) {
            drawerRecycler.addOnChildAttachStateChangeListener(new RecyclerView.OnChildAttachStateChangeListener() {
                @Override
                public void onChildViewAttachedToWindow(@NonNull View view) {
                    float offset = navLayout.isLargeScreenMode() ? navLayout.getDrawerOffset() : 1f;
                    applyRailItemOffset(view, drawerItemTitleId, offset, collapsedWidthPx);
                }

                @Override
                public void onChildViewDetachedFromWindow(@NonNull View view) {
                }
            });
        }

        navLayout.setDrawerStateListener(new DrawerLayout.DrawerStateListener() {
            @Override
            public void onStateChanged(@NonNull DrawerLayout.DrawerState state) {
                navLayout.removeCallbacks(offsetRunner);
                if (!navLayout.isLargeScreenMode()) {
                    applyAll.run();
                    return;
                }
                switch (state) {
                    case OPEN:
                    case CLOSE:
                        applyAll.run();
                        break;
                    case OPENING:
                    case CLOSING:
                        navLayout.post(offsetRunner);
                        break;
                }
            }
        });

        navLayout.post(applyAll);
    }

    /**
     * Detects whether Samsung One UI is running on this device so we preserve
     * Samsung One UI Color Palette RRO takeover instead of overriding it with Material DynamicColors.
     */
    public static boolean isSamsungOneUi() {
        try {
            String manufacturer = Build.MANUFACTURER != null ? Build.MANUFACTURER : "";
            if ("samsung".equalsIgnoreCase(manufacturer)) {
                return true;
            }
            Class<?> semBuild = Class.forName("android.os.Build$VERSION");
            semBuild.getDeclaredField("SEM_PLATFORM_INT");
            return true;
        } catch (Throwable ignored) {
            return false;
        }
    }

    /**
     * Applies Monet dynamic colors on non-Samsung Android 12+ devices while preserving
     * Samsung One UI Color Palette RRO takeover on Samsung devices.
     */
    public static void applyMonetIfAppropriate(Activity activity, boolean useDynamicColor) {
        if (!useDynamicColor || Build.VERSION.SDK_INT < 31) return;
        if (isSamsungOneUi()) {
            // Samsung One UI Color Palette RRO natively takes over sesl_* tokens via meta_998_sesl_app.xml.
            return;
        }
        try {
            com.google.android.material.color.DynamicColors.applyToActivityIfAvailable(activity);
        } catch (Throwable ignored) {
        }
    }

    public static void setMainRoundedCorners(View view, int mode) {
        if (view instanceof ToolbarLayout) {
            ToolbarLayout.MainRoundedCorners corners;
            switch (mode) {
                case 0:
                    corners = ToolbarLayout.MainRoundedCorners.NONE;
                    break;
                case 1:
                    corners = ToolbarLayout.MainRoundedCorners.TOP;
                    break;
                case 2:
                    corners = ToolbarLayout.MainRoundedCorners.BOTTOM;
                    break;
                default:
                    corners = ToolbarLayout.MainRoundedCorners.ALL;
                    break;
            }
            ((ToolbarLayout) view).setMainRoundedCorners(corners);
        }
    }
}
