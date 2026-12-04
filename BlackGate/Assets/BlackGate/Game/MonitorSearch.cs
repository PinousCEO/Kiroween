using System;
using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.InputSystem;

namespace BlackGate
{
    public partial class BlackGateGame
    {
        int requestedMarker, drawnMarker, textureLevel;
        float markerStarted, nextDisplayQuery;
        bool markerDismissed;
        Vector2 monitorMetres;
        Texture2D markerTexture;
        GUIStyle linkCaption;

        bool UpdateMonitorMarker()
        {
            bool connected = live && link != null && link.Fresh;
            int wanted = connected && link.head != null ? link.head.scanLevel : 0;
            if (wanted != 90 && wanted != 150 && wanted != 255) wanted = 0;
            float now = Time.realtimeSinceStartup;
            if (connected && now >= nextDisplayQuery)
            {
                nextDisplayQuery = now + 1;
                monitorMetres = GameDisplaySize();
            }
            if (wanted == 0)
            {
                requestedMarker = drawnMarker = 0;
                markerDismissed = false;
                return false;
            }
            if (requestedMarker == 0) markerStarted = now;
            requestedMarker = wanted;
            bool cancelInput = Application.isFocused && (Keyboard.current?.anyKey.wasPressedThisFrame == true ||
                Mouse.current?.leftButton.wasPressedThisFrame == true);
            if (now - markerStarted >= 23 || cancelInput)
                markerDismissed = true;
            if (markerDismissed) drawnMarker = 0;
            return !markerDismissed || Press(Key.Escape);
        }

        // This is the last screen overlay. An XR camera never renders the marker or the pairing code.
        void OnGUI()
        {
            if (headset || !live || rehearsal || link == null || Event.current.type != EventType.Repaint) return;
            if (requestedMarker > 0 && !markerDismissed && link.Fresh)
            {
                if (!markerTexture)
                {
                    markerTexture = new Texture2D(1, 1, TextureFormat.RGBA32, false) { name = "Yonder screen search" };
                }
                if (textureLevel != requestedMarker)
                {
                    markerTexture.SetPixel(0, 0, new Color32((byte)requestedMarker, 0, 0, 255));
                    markerTexture.Apply(false);
                    textureLevel = requestedMarker;
                }
                int oldDepth = GUI.depth;
                Color oldColor = GUI.color;
                GUI.depth = -3000;
                GUI.color = Color.white;
                GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), markerTexture, ScaleMode.StretchToFill, false);
                GUI.color = oldColor;
                GUI.depth = oldDepth;
                drawnMarker = requestedMarker;
            }
            else if (!link.Fresh && !string.IsNullOrEmpty(link.PairCode))
            {
                if (linkCaption == null)
                    linkCaption = new GUIStyle(GUI.skin.box) { alignment = TextAnchor.MiddleCenter };
                linkCaption.fontSize = Mathf.Clamp(Screen.height / 43, 16, 27);
                float width = Mathf.Min(Screen.width - 24, linkCaption.fontSize * 23);
                GUI.Box(new Rect((Screen.width - width) / 2, Screen.height * .90f, width, linkCaption.fontSize * 2),
                    "QUEST   ·   Wi-Fi pairing   " + link.PairCode, linkCaption);
            }
        }

#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
        [StructLayout(LayoutKind.Sequential)]
        struct WindowRect { public int left, top, right, bottom; }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct MonitorInfo
        {
            public int bytes;
            public WindowRect monitor, work;
            public uint flags;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string device;
        }
        [DllImport("user32.dll")] static extern IntPtr GetActiveWindow();
        [DllImport("user32.dll")] static extern IntPtr MonitorFromWindow(IntPtr window, uint flags);
        [DllImport("user32.dll")] static extern bool GetClientRect(IntPtr window, out WindowRect rect);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern bool GetMonitorInfo(IntPtr monitor, ref MonitorInfo info);
        [DllImport("gdi32.dll", CharSet = CharSet.Unicode)] static extern IntPtr CreateDC(string driver, string name, string output, IntPtr data);
        [DllImport("gdi32.dll")] static extern int GetDeviceCaps(IntPtr dc, int cap);
        [DllImport("gdi32.dll")] static extern bool DeleteDC(IntPtr dc);
#endif

        // Same GDI physical panel measurement as Yonder Win32.Monitors, scoped to the game window.
        static Vector2 GameDisplaySize()
        {
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
            var window = GetActiveWindow();
            if (window == IntPtr.Zero)
                using (var player = System.Diagnostics.Process.GetCurrentProcess()) window = player.MainWindowHandle;
            if (window == IntPtr.Zero || !GetClientRect(window, out var client)) return Vector2.zero;
            var info = new MonitorInfo { bytes = Marshal.SizeOf(typeof(MonitorInfo)) };
            if (!GetMonitorInfo(MonitorFromWindow(window, 2), ref info)) return Vector2.zero;
            int pixelsWide = info.monitor.right - info.monitor.left, pixelsHigh = info.monitor.bottom - info.monitor.top;
            if (pixelsWide <= 0 || pixelsHigh <= 0) return Vector2.zero;
            var dc = CreateDC("DISPLAY", info.device, null, IntPtr.Zero);
            if (dc == IntPtr.Zero) return Vector2.zero;
            try
            {
                float width = GetDeviceCaps(dc, 4) / 1000f, height = GetDeviceCaps(dc, 6) / 1000f;
                if (width < .07f || height < .07f) return Vector2.zero;
                if ((pixelsWide >= pixelsHigh) != (width >= height)) (width, height) = (height, width);
                var size = new Vector2(width * (client.right - client.left) / pixelsWide,
                    height * (client.bottom - client.top) / pixelsHigh);
                if (size.x <= 0 || size.y <= 0 || Screen.width <= 0 || Screen.height <= 0) return Vector2.zero;
                // Letterboxing and transient output changes can make the window encompass a different
                // rectangle from the rendered marker. Let the headset measure depth in that case.
                float renderAspect = (float)Screen.width / Screen.height;
                return Mathf.Abs(size.x / size.y / renderAspect - 1f) <= .05f ? size : Vector2.zero;
            }
            finally { DeleteDC(dc); }
#else
            return Vector2.zero;
#endif
        }
    }
}
