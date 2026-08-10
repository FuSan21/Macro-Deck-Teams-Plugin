using FlaUI.Core.AutomationElements;
using FlaUI.UIA3;
using System;
using System.Collections.Generic;
using System.Linq;

namespace FuSan21.MacroDeck.Teams.Uia
{
    /// <summary>
    /// A cached view over one application's UI Automation controls, addressed by
    /// AutomationId.
    ///
    /// AutomationIds are used rather than control names because they do not change with
    /// the user's display language — "microphone-button" is the same in every locale,
    /// whereas its name is "Unmute mic" in English and something else everywhere else.
    /// Names are still read, but only to determine state.
    ///
    /// Nothing here is Teams-specific: point it at a different window class (and, for
    /// native apps, no renderer class at all) and it serves any UIA-exposing application.
    /// </summary>
    internal sealed class UiaControlSurface : IDisposable
    {
        private readonly string _windowClass;
        private readonly string _rendererClass;
        private readonly UIA3Automation _automation = new UIA3Automation();
        private readonly Dictionary<string, AutomationElement> _cache = new Dictionary<string, AutomationElement>();

        private List<AutomationElement> _roots = new List<AutomationElement>();
        private List<IntPtr> _rootHandles = new List<IntPtr>();

        /// <param name="windowClass">Top-level window class fragment, e.g. "TeamsWebView".</param>
        /// <param name="rendererClass">
        /// Child window class hosting the content, e.g. "Chrome_RenderWidgetHostHWND".
        /// Pass null for native applications whose controls hang off the top-level window.
        /// </param>
        public UiaControlSurface(string windowClass, string rendererClass = null)
        {
            _windowClass = windowClass;
            _rendererClass = rendererClass;
        }

        /// <summary>Re-resolves the roots. Cheap enough to call on a poll tick.</summary>
        public void Refresh()
        {
            var handles = new List<IntPtr>();

            foreach (var window in NativeMethods.FindTopLevelWindows(_windowClass))
            {
                if (_rendererClass == null)
                {
                    handles.Add(window);
                    continue;
                }

                handles.AddRange(NativeMethods.FindChildWindows(window, _rendererClass));
            }

            // Only rebuild the element cache when the set of roots actually changed —
            // otherwise cached elements stay valid and we avoid re-walking the tree.
            if (handles.Count == _rootHandles.Count && !handles.Except(_rootHandles).Any())
            {
                return;
            }

            _rootHandles = handles;
            _cache.Clear();
            _roots = new List<AutomationElement>();

            foreach (var handle in handles)
            {
                try
                {
                    var root = _automation.FromHandle(handle);
                    if (root != null)
                    {
                        _roots.Add(root);
                    }
                }
                catch (Exception ex)
                {
                    PluginInstance.Logger.Trace("Could not attach to window {0}: {1}", handle, ex.Message);
                }
            }
        }

        /// <summary>
        /// Finds a control by AutomationId, using the cached element when it is still
        /// alive and re-resolving it when it is not.
        /// </summary>
        public AutomationElement Find(string automationId)
        {
            if (_cache.TryGetValue(automationId, out var cached))
            {
                try
                {
                    // Touching a property is the cheapest liveness check available.
                    _ = cached.Properties.Name.ValueOrDefault;
                    return cached;
                }
                catch
                {
                    _cache.Remove(automationId);
                }
            }

            foreach (var root in _roots)
            {
                try
                {
                    var element = root.FindFirstDescendant(cf => cf.ByAutomationId(automationId));
                    if (element != null)
                    {
                        _cache[automationId] = element;
                        return element;
                    }
                }
                catch (Exception ex)
                {
                    PluginInstance.Logger.Trace("Search for '{0}' failed: {1}", automationId, ex.Message);
                }
            }

            return null;
        }

        public bool IsPresent(string automationId) => Find(automationId) != null;

        /// <summary>The control's display name, which is where these apps encode state.</summary>
        public string ReadName(string automationId)
        {
            var element = Find(automationId);
            if (element == null)
            {
                return null;
            }

            try
            {
                return element.Name;
            }
            catch
            {
                _cache.Remove(automationId);
                return null;
            }
        }

        /// <summary>
        /// Activates a control. This uses the Invoke pattern rather than synthesised
        /// clicks or keystrokes, so it works while the target window is minimised or in
        /// the background and never steals focus.
        /// </summary>
        /// <param name="quiet">
        /// Suppresses the "not available" warning. Used by callers that retry on purpose —
        /// a miss while a flyout is still animating in is expected, not a fault, and
        /// warning about it makes a working action look broken in the log.
        /// </param>
        public bool Invoke(string automationId, bool quiet = false)
        {
            var element = Find(automationId);
            if (element == null)
            {
                if (!quiet)
                {
                    PluginInstance.Logger.Warning("Control '{0}' not available", automationId);
                }
                return false;
            }

            try
            {
                element.Patterns.Invoke.Pattern.Invoke();
                return true;
            }
            catch (Exception ex)
            {
                // The element may have been torn down between find and invoke.
                _cache.Remove(automationId);
                PluginInstance.Logger.Error("Invoke on '{0}' failed: {1}", automationId, ex.Message);
                return false;
            }
        }

        /// <summary>Expands a menu-style control, which has ExpandCollapse rather than Invoke.</summary>
        public bool Expand(string automationId)
        {
            var element = Find(automationId);
            if (element == null)
            {
                PluginInstance.Logger.Warning("Control '{0}' not available", automationId);
                return false;
            }

            try
            {
                element.Patterns.ExpandCollapse.Pattern.Expand();
                return true;
            }
            catch (Exception ex)
            {
                _cache.Remove(automationId);
                PluginInstance.Logger.Error("Expand on '{0}' failed: {1}", automationId, ex.Message);
                return false;
            }
        }

        public void Dispose()
        {
            _cache.Clear();
            _roots.Clear();
            try { _automation.Dispose(); } catch { }
        }
    }
}
