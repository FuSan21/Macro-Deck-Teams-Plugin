using System;
using System.Threading;

namespace FuSan21.MacroDeck.Teams.Uia
{
    /// <summary>
    /// Chromium — and therefore the WebView2 that new Teams is built on — only builds its
    /// accessibility tree once it believes an assistive technology is running. A plain UI
    /// Automation client is not enough: probing with WM_GETOBJECT leaves the tree empty and
    /// every control invisible.
    ///
    /// Setting the system "screen reader present" flag does trigger it, and the tree then
    /// stays built for the lifetime of the process — so the flag only needs to be raised
    /// briefly, once per Teams launch, and can be put straight back.
    ///
    /// This is a system-wide flag while it is set, so it is opt-in and never silent.
    /// </summary>
    internal static class AccessibilityActivator
    {
        private static readonly object Gate = new object();

        /// <summary>
        /// Raises the screen-reader flag long enough for Chromium to notice, then restores
        /// whatever it was before. Returns false if the flag was already set by something
        /// else (a real screen reader), in which case there is nothing to do.
        /// </summary>
        public static bool Activate(int holdMilliseconds = 1200)
        {
            lock (Gate)
            {
                try
                {
                    var original = NativeMethods.GetScreenReaderFlag();
                    if (original)
                    {
                        PluginInstance.Logger.Info("Screen reader flag already set; accessibility should be available");
                        return true;
                    }

                    PluginInstance.Logger.Info("Briefly raising the screen reader flag so Teams builds its accessibility tree");
                    NativeMethods.SetScreenReaderFlag(true);

                    try
                    {
                        Thread.Sleep(holdMilliseconds);
                    }
                    finally
                    {
                        // Always put it back, even if the wait is interrupted.
                        NativeMethods.SetScreenReaderFlag(false);
                    }

                    PluginInstance.Logger.Info("Screen reader flag restored");
                    return true;
                }
                catch (Exception ex)
                {
                    PluginInstance.Logger.Error("Failed to activate accessibility:\n{0}", ex);
                    return false;
                }
            }
        }
    }
}
