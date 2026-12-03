using System.Collections.Generic;
using DestroyAMountain.Bootstrap;
using DestroyAMountain.Core;
using DestroyAMountain.Gameplay;
using DestroyAMountain.Player;
using DestroyAMountain.Tools;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DestroyAMountain.UI
{
    public enum HudLayout
    {
        Horizontal,
        Vertical,
    }

    /// <summary>
    /// Main HUD built entirely in code (no prefab dependency): mountain name, animated remaining counter,
    /// percentage + progress bar, stats, current tool, rates, ETA, last event, notification feed,
    /// crosshair and target info. Switches between horizontal (16:9) and vertical (9:16, TikTok) layouts
    /// automatically from the screen aspect. All strings come from localization keys.
    /// </summary>
    public sealed class HudController : MonoBehaviour
    {
        private const int MaxFeed = 5;
        private const float FeedLifetime = 7f;

        private GameSession _session;
        private ToolController _tools;
        private CameraDirector _cameras;

        private Canvas _canvas;
        private CanvasScaler _scaler;
        private RectTransform _top, _stats, _events, _bottom, _wallet;
        private TextMeshProUGUI _coins, _coinRate, _backpack;
        private TextMeshProUGUI _title, _remaining, _percent, _statsText, _eventHeader, _eventText, _targetText, _controls, _loading, _cameraLabel;
        private RectTransform _barFill;
        private Image _crosshair;
        private readonly List<FeedLine> _feed = new List<FeedLine>();
        private double _displayRemaining = -1;
        private HudLayout _layout = (HudLayout)(-1);
        private float _nextStatsRefresh;

        private sealed class FeedLine
        {
            public TextMeshProUGUI Text;
            public float Born;
        }

        public bool Visible
        {
            get => _canvas != null && _canvas.enabled;
            set { if (_canvas != null) _canvas.enabled = value; }
        }

        public void Build()
        {
            var root = new GameObject("HUD", typeof(RectTransform));
            root.transform.SetParent(transform, false);
            _canvas = root.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 10;
            _scaler = root.AddComponent<CanvasScaler>();
            _scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            _scaler.referenceResolution = new Vector2(1920, 1080);
            _scaler.matchWidthOrHeight = 0.5f;

            _top = Panel(root.transform, "Top");
            _title = Label(_top, "Title", 28, FontStyles.Bold, TextAlignmentOptions.Center, new Color(1f, 1f, 1f, 0.85f));
            _remaining = Label(_top, "Remaining", 64, FontStyles.Bold, TextAlignmentOptions.Center, Color.white);
            _percent = Label(_top, "Percent", 40, FontStyles.Bold, TextAlignmentOptions.Center, new Color(1f, 0.86f, 0.3f));
            BuildBar(_top);

            _wallet = Panel(root.transform, "Wallet");
            _coins = Label(_wallet, "Coins", 44, FontStyles.Bold, TextAlignmentOptions.TopLeft, new Color(1f, 0.84f, 0.3f));
            _coinRate = Label(_wallet, "CoinRate", 24, FontStyles.Bold, TextAlignmentOptions.TopLeft, new Color(1f, 0.92f, 0.6f));
            _backpack = Label(_wallet, "Backpack", 22, FontStyles.Normal, TextAlignmentOptions.TopLeft, new Color(1f, 1f, 1f, 0.85f));

            _stats = Panel(root.transform, "Stats");
            _statsText = Label(_stats, "StatsText", 26, FontStyles.Normal, TextAlignmentOptions.TopLeft, Color.white);

            _events = Panel(root.transform, "Events");
            _eventHeader = Label(_events, "EventHeader", 24, FontStyles.Bold, TextAlignmentOptions.TopRight, new Color(1f, 0.86f, 0.3f));
            _eventText = Label(_events, "EventText", 28, FontStyles.Bold, TextAlignmentOptions.TopRight, Color.white);
            for (int i = 0; i < MaxFeed; i++)
            {
                var t = Label(_events, "Feed" + i, 24, FontStyles.Normal, TextAlignmentOptions.TopRight, Color.white);
                t.gameObject.SetActive(false);
                _feed.Add(new FeedLine { Text = t, Born = -100f });
            }

            _bottom = Panel(root.transform, "Bottom");
            _controls = Label(_bottom, "Controls", 20, FontStyles.Normal, TextAlignmentOptions.Bottom, new Color(1f, 1f, 1f, 0.65f));
            _cameraLabel = Label(_bottom, "Camera", 22, FontStyles.Bold, TextAlignmentOptions.Bottom, new Color(1f, 1f, 1f, 0.8f));

            var cross = new GameObject("Crosshair", typeof(RectTransform));
            cross.transform.SetParent(root.transform, false);
            _crosshair = cross.AddComponent<Image>();
            _crosshair.color = new Color(1f, 1f, 1f, 0.8f);
            var crt = (RectTransform)cross.transform;
            crt.anchorMin = crt.anchorMax = new Vector2(0.5f, 0.5f);
            crt.sizeDelta = new Vector2(6, 6);

            _targetText = Label((RectTransform)root.transform, "Target", 22, FontStyles.Bold, TextAlignmentOptions.Top, Color.white);
            var trt = _targetText.rectTransform;
            trt.anchorMin = trt.anchorMax = new Vector2(0.5f, 0.5f);
            trt.pivot = new Vector2(0.5f, 1f);
            trt.sizeDelta = new Vector2(600, 40);
            trt.anchoredPosition = new Vector2(0, -24);

            _loading = Label((RectTransform)root.transform, "Loading", 44, FontStyles.Bold, TextAlignmentOptions.Center, Color.white);
            var lrt = _loading.rectTransform;
            lrt.anchorMin = Vector2.zero;
            lrt.anchorMax = Vector2.one;
            lrt.offsetMin = lrt.offsetMax = Vector2.zero;
            _loading.gameObject.SetActive(false);

            ApplyLayout();
        }

        public void Bind(GameSession session, ToolController tools, CameraDirector cameras)
        {
            _session = session;
            _tools = tools;
            _cameras = cameras;
            _session.Bus.Subscribe<NotificationEvent>(OnNotification);
            _session.Bus.Subscribe<MountainReloadedEvent>(OnReloaded);
            _session.Loc.LanguageChanged += RefreshStatic;
            _displayRemaining = session.World.State.RemainingUnits;
            RefreshStatic();
        }

        private void OnDestroy()
        {
            if (_session != null)
            {
                _session.Bus.Unsubscribe<NotificationEvent>(OnNotification);
                _session.Bus.Unsubscribe<MountainReloadedEvent>(OnReloaded);
                _session.Loc.LanguageChanged -= RefreshStatic;
            }
        }

        public void SetLoading(string text)
        {
            if (_loading == null) return;
            _loading.gameObject.SetActive(!string.IsNullOrEmpty(text));
            _loading.text = text;
        }

        private void OnReloaded(MountainReloadedEvent e) => _displayRemaining = -1; // snap, don't animate a load

        private void RefreshStatic()
        {
            if (_session == null) return;
            var loc = _session.Loc;
            string title = loc.Get(_session.World.Definition.NameKey).ToUpperInvariant();
            if (_session.Rules.Id != Gameplay.GameModeRules.ClassicId) title += "  ·  " + loc.Get(_session.Rules.NameKey).ToUpperInvariant();
            _title.text = title;
            _eventHeader.text = loc.Get("hud.last_event");
            _controls.text = loc.Get("hud.controls");
        }

        private void OnNotification(NotificationEvent e)
        {
            // Shift lines down and put the newest at the top.
            for (int i = _feed.Count - 1; i > 0; i--)
            {
                _feed[i].Text.text = _feed[i - 1].Text.text;
                _feed[i].Text.color = _feed[i - 1].Text.color;
                _feed[i].Born = _feed[i - 1].Born;
            }
            _feed[0].Text.text = e.Text;
            _feed[0].Text.color = ColorFor(e.Kind);
            _feed[0].Born = Time.unscaledTime;
        }

        private static Color ColorFor(NotificationKind k)
        {
            switch (k)
            {
                case NotificationKind.Rare: return new Color(0.55f, 1f, 0.95f);
                case NotificationKind.Success: return new Color(0.5f, 1f, 0.5f);
                case NotificationKind.Warning: return new Color(1f, 0.55f, 0.4f);
                case NotificationKind.Event: return new Color(1f, 0.86f, 0.3f);
                default: return Color.white;
            }
        }

        private void Update()
        {
            if (_canvas == null) return;
            ApplyLayout();
            if (_session == null) return;

            var loc = _session.Loc;
            var nf = loc.Numbers;
            var state = _session.World.State;

            // Smooth counter: exponential approach, snaps when close. Handles jumps of millions gracefully.
            double target = state.RemainingUnits;
            if (_displayRemaining < 0) _displayRemaining = target;
            double k = 1.0 - System.Math.Exp(-Time.unscaledDeltaTime * 7.0);
            _displayRemaining += (target - _displayRemaining) * k;
            if (System.Math.Abs(target - _displayRemaining) < 1.0) _displayRemaining = target;

            _remaining.text = state.IsCompleted ? loc.Get("hud.completed") : loc.Format("hud.remaining", nf.Grouped((long)System.Math.Round(_displayRemaining)));
            double completion = 1.0 - _displayRemaining / state.InitialUnits;
            completion = System.Math.Max(0, System.Math.Min(1, completion));
            _percent.text = nf.Percent(completion, 2);
            _barFill.anchorMax = new Vector2((float)completion, 1f);

            if (Time.unscaledTime >= _nextStatsRefresh)
            {
                _nextStatsRefresh = Time.unscaledTime + 0.2f;
                RefreshStats();
            }

            if (_tools != null && _tools.HasTarget)
            {
                var m = _session.World.Materials.Get(_tools.TargetMaterial);
                string name = m != null ? loc.Get(m.LocalizationKey) : "?";
                if (_tools.TargetTooHard)
                {
                    var needed = _session.Progression.FirstToolAbleToMine(_tools.TargetMaterial);
                    _targetText.text = "<color=#FF8C66>" + loc.Format("hud.block_needs", name, needed != null ? loc.Get(needed.NameKey) : "?") + "</color>";
                }
                else
                {
                    _targetText.text = loc.Format("hud.block_info", name, nf.Grouped(_tools.TargetRemaining), nf.Grouped(_tools.TargetCapacity));
                }
            }
            else
            {
                _targetText.text = string.Empty;
            }
            _crosshair.enabled = _cameras == null || _cameras.Mode == CameraMode.FirstPerson;
            _cameraLabel.text = _cameras == null || _cameras.Mode == CameraMode.FirstPerson
                ? string.Empty
                : loc.Get(_cameras.Mode == CameraMode.Cinematic ? "camera.cinematic" : "camera.auto");

            float now = Time.unscaledTime;
            foreach (var f in _feed)
            {
                float age = now - f.Born;
                bool show = age < FeedLifetime && !string.IsNullOrEmpty(f.Text.text);
                if (f.Text.gameObject.activeSelf != show) f.Text.gameObject.SetActive(show);
                if (show)
                {
                    var c = f.Text.color;
                    c.a = Mathf.Clamp01((FeedLifetime - age) / 1.5f);
                    f.Text.color = c;
                }
            }
        }

        private void RefreshStats()
        {
            var loc = _session.Loc;
            var nf = loc.Numbers;
            var state = _session.World.State;
            double eta = RateTracker.EstimateSeconds(state.RemainingUnits, _session.NetRate);
            string etaText = double.IsInfinity(eta) ? loc.Get("hud.eta_unknown") : loc.Format("hud.eta", NumberFormatter.Duration(eta));

            var sb = new System.Text.StringBuilder(256);
            sb.AppendLine(loc.Format("hud.destroyed", nf.Grouped(state.TotalDestroyed)));
            sb.AppendLine(loc.Format("hud.restored", nf.Grouped(state.TotalRestored)));
            if (state.RemainingUnits > state.InitialUnits)
                sb.AppendLine(loc.Format("hud.growth", nf.Grouped(state.RemainingUnits - state.InitialUnits)));
            sb.AppendLine(loc.Format("hud.mining_speed", nf.Grouped((long)_session.PlayerRate.Rate)));
            var prog = _session.Progression;
            if (prog.AutomationDps > 0)
                sb.AppendLine(loc.Format("hud.auto_mining", nf.Compact(_session.Automation.UnitsPerSecond(prog.AutomationDps))));
            sb.AppendLine(loc.Format("hud.current_tool", loc.Get(_session.CurrentTool.NameKey)));
            sb.Append(etaText);
            _statsText.text = sb.ToString();

            double coins = prog.Coins;
            _coins.text = loc.Format("hud.coins", coins < 1_000_000 ? nf.Grouped((long)coins) : nf.Compact(coins));
            _coinRate.text = _session.CoinRate >= 0.05 ? loc.Format("hud.coin_rate", nf.Compact(_session.CoinRate)) : string.Empty;
            double stock = prog.AutoSell ? 0 : prog.InventoryValue;
            _backpack.text = stock >= 1 ? loc.Format("hud.backpack", nf.Compact(stock)) : string.Empty;
            _eventText.text = string.IsNullOrEmpty(_session.LastEventText) ? loc.Get("hud.no_events") : _session.LastEventText;
        }

        private void ApplyLayout()
        {
            var layout = Screen.height > Screen.width ? HudLayout.Vertical : HudLayout.Horizontal;
            if (layout == _layout) return;
            _layout = layout;

            if (layout == HudLayout.Horizontal)
            {
                _scaler.referenceResolution = new Vector2(1920, 1080);
                Place(_top, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0, -20), new Vector2(1100, 230));
                Place(_wallet, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(30, -24), new Vector2(560, 150));
                Place(_stats, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(30, 70), new Vector2(700, 230));
                Place(_events, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-30, -260), new Vector2(620, 420));
                Place(_bottom, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0, 14), new Vector2(1500, 70));
            }
            else
            {
                // 9:16: large counter on top, mountain in the middle, events lower-middle,
                // leaving bottom ~20% free for the platform's chat/buttons (configurable in Phase 3).
                _scaler.referenceResolution = new Vector2(1080, 1920);
                Place(_top, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0, -90), new Vector2(1000, 260));
                Place(_wallet, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(40, -370), new Vector2(700, 140));
                Place(_stats, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(40, -520), new Vector2(700, 230));
                Place(_events, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0, 420), new Vector2(980, 330));
                Place(_bottom, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0, 360), new Vector2(1000, 60));
            }
            _eventHeader.alignment = _eventText.alignment = layout == HudLayout.Horizontal ? TextAlignmentOptions.TopRight : TextAlignmentOptions.Top;
            foreach (var f in _feed) f.Text.alignment = _eventHeader.alignment;
        }

        // ---------------- builders ----------------

        private static RectTransform Panel(Transform parent, string name)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var v = go.AddComponent<VerticalLayoutGroup>();
            v.childControlHeight = true;
            v.childControlWidth = true;
            v.childForceExpandHeight = false;
            v.childForceExpandWidth = true;
            v.spacing = 4;
            return (RectTransform)go.transform;
        }

        private static void Place(RectTransform rt, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size)
        {
            rt.anchorMin = rt.anchorMax = anchor;
            rt.pivot = pivot;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
        }

        private static TextMeshProUGUI Label(RectTransform parent, string name, float size, FontStyles style, TextAlignmentOptions align, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var t = go.AddComponent<TextMeshProUGUI>();
            t.fontSize = size;
            t.fontStyle = style;
            t.alignment = align;
            t.color = color;
            t.raycastTarget = false;
            t.outlineWidth = 0.18f;
            t.outlineColor = new Color32(0, 0, 0, 200);
            return t;
        }

        private void BuildBar(RectTransform parent)
        {
            var bg = new GameObject("ProgressBar", typeof(RectTransform));
            bg.transform.SetParent(parent, false);
            var bgImg = bg.AddComponent<Image>();
            bgImg.color = new Color(0f, 0f, 0f, 0.55f);
            bgImg.raycastTarget = false;
            var le = bg.AddComponent<LayoutElement>();
            le.preferredHeight = 26;

            var fill = new GameObject("Fill", typeof(RectTransform));
            fill.transform.SetParent(bg.transform, false);
            var fImg = fill.AddComponent<Image>();
            fImg.color = new Color(1f, 0.72f, 0.18f);
            fImg.raycastTarget = false;
            _barFill = (RectTransform)fill.transform;
            _barFill.anchorMin = Vector2.zero;
            _barFill.anchorMax = new Vector2(0f, 1f);
            _barFill.offsetMin = new Vector2(3, 3);
            _barFill.offsetMax = new Vector2(-3, -3);
        }
    }
}
