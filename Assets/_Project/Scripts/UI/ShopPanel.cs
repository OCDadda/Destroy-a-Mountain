using System;
using System.Collections.Generic;
using DestroyAMountain.Bootstrap;
using DestroyAMountain.Gameplay;
using DestroyAMountain.Mountain;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DestroyAMountain.UI
{
    /// <summary>
    /// Shop (Tab / B / gamepad Y): tools, workshop upgrades, automation, research and inventory.
    /// Built entirely in code like the HUD. Rows are rebuilt when the tab or progression changes and their
    /// texts/buttons refreshed a few times per second, so prices and affordability are always current.
    /// </summary>
    public sealed class ShopPanel : MonoBehaviour
    {
        private enum Tab
        {
            Tools = 0,
            Upgrades = 1,
            Automation = 2,
            Research = 3,
            Inventory = 4,
        }

        private static readonly string[] TabKeys = { "shop.tab.tools", "shop.tab.upgrades", "shop.tab.automation", "shop.tab.research", "shop.tab.inventory" };
        private static readonly Color PanelColor = new Color(0.07f, 0.08f, 0.11f, 0.96f);
        private static readonly Color RowColor = new Color(1f, 1f, 1f, 0.05f);
        private static readonly Color HeaderRowColor = new Color(1f, 0.72f, 0.18f, 0.12f);
        private static readonly Color ButtonColor = new Color(0.98f, 0.66f, 0.12f);
        private static readonly Color ButtonDisabled = new Color(0.3f, 0.3f, 0.33f);
        private static readonly Color TabActive = new Color(0.98f, 0.66f, 0.12f);
        private static readonly Color TabIdle = new Color(0.18f, 0.19f, 0.23f);
        private static readonly Color Gold = new Color(1f, 0.84f, 0.3f);
        private static readonly Color Muted = new Color(1f, 1f, 1f, 0.6f);

        private GameSession _session;
        private ProgressionService _prog;
        private Canvas _canvas;
        private CanvasScaler _scaler;
        private RectTransform _panel, _content;
        private TextMeshProUGUI _title, _coins, _hint;
        private readonly List<(Image image, TextMeshProUGUI label)> _tabs = new List<(Image, TextMeshProUGUI)>();
        private readonly List<Row> _rows = new List<Row>();
        private Tab _tab = Tab.Tools;
        private bool _dirty = true;
        private float _nextRefresh;
        private bool _vertical;
        private int _inventoryRows = -1;
        private CursorLockMode _cursorBefore = CursorLockMode.Locked;

        private sealed class Row
        {
            public GameObject Root;
            public TextMeshProUGUI Name, Detail, Price, ButtonLabel;
            public Image ButtonImage;
            public Button Button;
            /// <summary>Refreshes texts; returns whether the button can be pressed.</summary>
            public Func<Row, bool> Refresh;
        }

        public bool IsOpen => _canvas != null && _canvas.enabled;

        public void Build(GameSession session)
        {
            _session = session;
            _prog = session.Progression;
            _prog.Changed += MarkDirty;
            _session.Loc.LanguageChanged += RebuildStatic;

            var root = new GameObject("ShopCanvas", typeof(RectTransform));
            root.transform.SetParent(transform, false);
            _canvas = root.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 30;
            _scaler = root.AddComponent<CanvasScaler>();
            _scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            _scaler.matchWidthOrHeight = 0.5f;
            root.AddComponent<GraphicRaycaster>();

            // Dim the game and swallow clicks outside the panel.
            var dim = NewImage(root.transform, "Dim", new Color(0f, 0f, 0f, 0.55f), true);
            Stretch(dim.rectTransform);

            var panelImage = NewImage(root.transform, "Panel", PanelColor, true);
            _panel = panelImage.rectTransform;
            _panel.anchorMin = _panel.anchorMax = new Vector2(0.5f, 0.5f);
            _panel.pivot = new Vector2(0.5f, 0.5f);
            var v = _panel.gameObject.AddComponent<VerticalLayoutGroup>();
            v.padding = new RectOffset(28, 28, 22, 22);
            v.spacing = 14;
            v.childControlWidth = true;
            v.childControlHeight = true;
            v.childForceExpandWidth = true;
            v.childForceExpandHeight = false;

            // Header: title + coins
            var header = NewRow(_panel, "Header", 64, 20);
            _title = NewLabel(header, "Title", 42, FontStyles.Bold, TextAlignmentOptions.Left, Color.white);
            Flex(_title.gameObject, 1);
            _coins = NewLabel(header, "Coins", 38, FontStyles.Bold, TextAlignmentOptions.Right, Gold);
            Flex(_coins.gameObject, 1);

            // Tabs
            var tabs = NewRow(_panel, "Tabs", 58, 8);
            for (int i = 0; i < TabKeys.Length; i++)
            {
                int index = i;
                var (img, label) = NewButton(tabs, "Tab" + i, () => SelectTab((Tab)index));
                Flex(img.gameObject, 1);
                _tabs.Add((img, label));
            }

            // Scrollable list
            var scrollGo = new GameObject("Scroll", typeof(RectTransform));
            scrollGo.transform.SetParent(_panel, false);
            var scrollLe = scrollGo.AddComponent<LayoutElement>();
            scrollLe.flexibleHeight = 1;
            scrollLe.minHeight = 200;
            var viewport = (RectTransform)scrollGo.transform;
            scrollGo.AddComponent<RectMask2D>();
            var hitArea = scrollGo.AddComponent<Image>();
            hitArea.color = new Color(0, 0, 0, 0.001f); // receives scroll-wheel events
            var contentGo = new GameObject("Content", typeof(RectTransform));
            contentGo.transform.SetParent(viewport, false);
            _content = (RectTransform)contentGo.transform;
            _content.anchorMin = new Vector2(0f, 1f);
            _content.anchorMax = new Vector2(1f, 1f);
            _content.pivot = new Vector2(0.5f, 1f);
            _content.offsetMin = _content.offsetMax = Vector2.zero;
            var cv = contentGo.AddComponent<VerticalLayoutGroup>();
            cv.spacing = 8;
            cv.childControlWidth = true;
            cv.childControlHeight = true;
            cv.childForceExpandWidth = true;
            cv.childForceExpandHeight = false;
            var fitter = contentGo.AddComponent<ContentSizeFitter>();
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            var scroll = scrollGo.AddComponent<ScrollRect>();
            scroll.viewport = viewport;
            scroll.content = _content;
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 40f;

            _hint = NewLabel(_panel, "Hint", 22, FontStyles.Normal, TextAlignmentOptions.Center, Muted);

            ApplyLayout(force: true);
            RebuildStatic();
            _canvas.enabled = false;
        }

        private void OnDestroy()
        {
            if (_prog != null) _prog.Changed -= MarkDirty;
            if (_session != null) _session.Loc.LanguageChanged -= RebuildStatic;
        }

        public void Toggle()
        {
            if (IsOpen) Close();
            else Open();
        }

        public void Open()
        {
            if (_canvas == null) return;
            _cursorBefore = Cursor.lockState;
            _canvas.enabled = true;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            _dirty = true;
        }

        public void Close()
        {
            if (_canvas == null || !_canvas.enabled) return;
            _canvas.enabled = false;
            if (_cursorBefore == CursorLockMode.Locked)
            {
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
            }
        }

        private void MarkDirty() => _dirty = true;

        private int CountStockedMaterials()
        {
            int n = 0;
            foreach (var m in _prog.Materials.All) if (_prog.Inventory.Get(m.Id) > 0) n++;
            return n;
        }

        private void SelectTab(Tab tab)
        {
            _tab = tab;
            _dirty = true;
        }

        private void RebuildStatic()
        {
            if (_session == null) return;
            var loc = _session.Loc;
            _title.text = loc.Get("shop.title");
            _hint.text = loc.Get("shop.hint");
            for (int i = 0; i < _tabs.Count; i++) _tabs[i].label.text = loc.Get(TabKeys[i]);
            _dirty = true;
        }

        private void Update()
        {
            if (!IsOpen) return;
            ApplyLayout(false);
            if (_dirty)
            {
                _dirty = false;
                RebuildRows();
                _nextRefresh = 0;
            }
            if (Time.unscaledTime >= _nextRefresh)
            {
                _nextRefresh = Time.unscaledTime + 0.2f;
                RefreshRows();
            }
        }

        private void ApplyLayout(bool force)
        {
            bool vertical = Screen.height > Screen.width;
            if (!force && vertical == _vertical) return;
            _vertical = vertical;
            _scaler.referenceResolution = vertical ? new Vector2(1080, 1920) : new Vector2(1920, 1080);
            _panel.sizeDelta = vertical ? new Vector2(1020, 1500) : new Vector2(1400, 900);
            _panel.anchoredPosition = Vector2.zero;
        }

        // ------------------------------------------------------------------ rows

        private void RefreshRows()
        {
            _coins.text = _session.Loc.Format("hud.coins", Money(_prog.Coins));
            // A new material entered the inventory: rebuild so it gets a row (amounts refresh in place).
            if (_tab == Tab.Inventory && CountStockedMaterials() != _inventoryRows) _dirty = true;
            for (int i = 0; i < _tabs.Count; i++) _tabs[i].image.color = i == (int)_tab ? TabActive : TabIdle;
            foreach (var r in _rows)
            {
                bool can = r.Refresh(r);
                if (r.Button != null)
                {
                    r.Button.interactable = can;
                    r.ButtonImage.color = can ? ButtonColor : ButtonDisabled;
                }
            }
        }

        private void RebuildRows()
        {
            foreach (var r in _rows) Destroy(r.Root);
            _rows.Clear();
            switch (_tab)
            {
                case Tab.Tools: BuildTools(); break;
                case Tab.Upgrades: BuildUpgrades(); break;
                case Tab.Automation: BuildAutomation(); break;
                case Tab.Research: BuildResearch(); break;
                default: BuildInventory(); break;
            }
            _inventoryRows = _tab == Tab.Inventory ? CountStockedMaterials() : -1;
            RefreshRows();
        }

        private void BuildTools()
        {
            var loc = _session.Loc;
            foreach (var tool in _prog.Tools)
            {
                var t = tool;
                AddRow(r =>
                {
                    bool owned = _prog.OwnsTool(t.Id);
                    bool equipped = _session.CurrentTool.Id == t.Id;
                    r.Name.text = loc.Get(t.NameKey) + "  <size=70%><color=#FFFFFF99>" + loc.Format("shop.tier", t.Tier) + "</color></size>";
                    r.Detail.text = ToolDetail(t);
                    if (owned)
                    {
                        r.Price.text = string.Empty;
                        r.ButtonLabel.text = loc.Get(equipped ? "shop.equipped" : "shop.equip");
                        return !equipped;
                    }
                    if (!_prog.IsToolUnlockable(t))
                    {
                        r.Price.text = Money(_prog.ToolPrice(t));
                        r.ButtonLabel.text = loc.Get("shop.locked");
                        return false;
                    }
                    double price = _prog.ToolPrice(t);
                    r.Price.text = Money(price);
                    r.ButtonLabel.text = loc.Get("shop.buy");
                    return _prog.Coins >= price;
                }, () =>
                {
                    if (_prog.OwnsTool(t.Id)) _session.SelectTool(t.Id);
                    else Report(_prog.BuyTool(t.Id));
                });
            }
        }

        private string ToolDetail(ToolDefinitionData t)
        {
            var loc = _session.Loc;
            var nf = loc.Numbers;
            string power = t.Mode == ToolUseMode.Continuous
                ? loc.Format("shop.tool_continuous", nf.Compact(_prog.ToolDamage(t)))
                : loc.Format("shop.tool_swing", nf.Compact(_prog.ToolDamage(t)), nf.Decimal(_prog.ToolHitsPerSecond(t), 2));
            var unlocks = new List<string>();
            foreach (var m in _prog.Materials.All)
                if (m.RequiredToolTier == t.Tier) unlocks.Add(loc.Get(m.LocalizationKey));
            string area = loc.Format("shop.tool_area", _prog.ToolSpillRadius(t));
            return unlocks.Count == 0 ? power + " · " + area : power + " · " + area + " · " + loc.Format("shop.tool_unlocks", string.Join(", ", unlocks));
        }

        private void BuildUpgrades()
        {
            var loc = _session.Loc;
            foreach (var upgrade in _prog.Upgrades)
            {
                var u = upgrade;
                AddRow(r =>
                {
                    int level = _prog.UpgradeLevel(u.Id);
                    r.Name.text = loc.Get(u.NameKey) + "  <size=70%><color=#FFFFFF99>" + loc.Format("shop.level", level, u.MaxLevel) + "</color></size>";
                    if (!_prog.IsUpgradeVisible(u))
                    {
                        r.Detail.text = u.RequiresAutomation ? loc.Get("shop.requires_miner") : loc.Format("shop.requires_tier", u.RequiredToolTier);
                        r.Price.text = string.Empty;
                        r.ButtonLabel.text = loc.Get("shop.locked");
                        return false;
                    }
                    r.Detail.text = loc.Format("shop.per_level", StatText.Describe(u.Effect, 1, loc)) +
                                    (level > 0 ? " · " + loc.Format("shop.total", StatText.Describe(u.Effect, level, loc)) : string.Empty);
                    if (level >= u.MaxLevel)
                    {
                        r.Price.text = string.Empty;
                        r.ButtonLabel.text = loc.Get("shop.max");
                        return false;
                    }
                    double price = _prog.UpgradePrice(u);
                    r.Price.text = Money(price);
                    r.ButtonLabel.text = loc.Get("shop.buy");
                    return _prog.Coins >= price;
                }, () => Report(_prog.BuyUpgrade(u.Id)));
            }
        }

        private void BuildAutomation()
        {
            var loc = _session.Loc;
            var nf = loc.Numbers;
            AddInfoRow(r =>
            {
                double dps = _prog.AutomationDps;
                r.Name.text = loc.Format("shop.automation_total", nf.Compact(_session.Automation.UnitsPerSecond(dps)));
                r.Detail.text = loc.Format("shop.automation_detail", nf.Compact(dps), _prog.TotalMiners);
            });
            foreach (var miner in _prog.Miners)
            {
                var m = miner;
                AddRow(r =>
                {
                    int count = _prog.MinerCount(m.Id);
                    r.Name.text = loc.Get(m.NameKey) + (count > 0 ? "  <size=70%><color=#FFFFFF99>x" + count + "</color></size>" : string.Empty);
                    if (!_prog.IsMinerVisible(m))
                    {
                        r.Detail.text = loc.Format("shop.requires_tier", m.RequiredToolTier);
                        r.Price.text = string.Empty;
                        r.ButtonLabel.text = loc.Get("shop.locked");
                        return false;
                    }
                    double each = m.DamagePerSecond * _prog.Stats[ProgressionStat.AutomationRate];
                    r.Detail.text = loc.Format("shop.miner_detail", nf.Compact(each), nf.Compact(each * count));
                    double price = _prog.MinerPrice(m);
                    r.Price.text = Money(price);
                    r.ButtonLabel.text = loc.Get("shop.buy");
                    return _prog.Coins >= price;
                }, () => Report(_prog.BuyMiner(m.Id)));
            }
        }

        private void BuildResearch()
        {
            var loc = _session.Loc;
            foreach (TechCategory category in Enum.GetValues(typeof(TechCategory)))
            {
                var cat = category;
                AddHeaderRow(loc.Get("tech.category." + cat.ToString().ToLowerInvariant()));
                foreach (var node in _prog.Tech)
                {
                    if (node.Category != cat) continue;
                    var n = node;
                    AddRow(r =>
                    {
                        bool done = _prog.HasTech(n.Id);
                        r.Name.text = loc.Get(n.NameKey);
                        string effects = StatText.Describe(n.Effects, loc);
                        if (done)
                        {
                            r.Detail.text = effects;
                            r.Price.text = string.Empty;
                            r.ButtonLabel.text = loc.Get("shop.researched");
                            return false;
                        }
                        if (!_prog.PrerequisitesMet(n))
                        {
                            var names = new List<string>();
                            foreach (var req in n.Requires)
                            {
                                var rn = _prog.FindTech(req);
                                if (rn != null && !_prog.HasTech(req)) names.Add(loc.Get(rn.NameKey));
                            }
                            r.Detail.text = effects + " · " + loc.Format("shop.requires", string.Join(", ", names));
                            r.Price.text = Money(_prog.TechPrice(n));
                            r.ButtonLabel.text = loc.Get("shop.locked");
                            return false;
                        }
                        double price = _prog.TechPrice(n);
                        r.Detail.text = effects;
                        r.Price.text = Money(price);
                        r.ButtonLabel.text = loc.Get("shop.research");
                        return _prog.Coins >= price;
                    }, () => Report(_prog.BuyTech(n.Id)));
                }
            }
        }

        private void BuildInventory()
        {
            var loc = _session.Loc;
            var nf = loc.Numbers;
            AddRow(r =>
            {
                r.Name.text = loc.Get(_prog.AutoSell ? "shop.autosell_on" : "shop.sell_all");
                r.Detail.text = _prog.AutoSell ? loc.Get("shop.autosell_detail") : loc.Get("shop.sell_detail");
                double value = _prog.InventoryValue;
                r.Price.text = value > 0 ? Money(value) : string.Empty;
                r.ButtonLabel.text = loc.Get("shop.sell");
                return value > 0;
            }, () => Sold(_prog.SellAll()));
            foreach (var material in _prog.Materials.All)
            {
                var m = material;
                if (_prog.Inventory.Get(m.Id) <= 0) continue;
                AddRow(r =>
                {
                    double amount = _prog.Inventory.Get(m.Id);
                    double unit = _prog.SellValueOf(m.Id);
                    r.Name.text = loc.Get(m.LocalizationKey);
                    r.Detail.text = loc.Format("shop.inventory_detail", nf.Compact(Math.Floor(amount)), nf.Decimal(unit, unit < 10 ? 2 : 0));
                    r.Price.text = amount > 0 ? Money(amount * unit) : string.Empty;
                    r.ButtonLabel.text = loc.Get("shop.sell");
                    return amount > 0;
                }, () => Sold(_prog.SellMaterial(m.Id)));
            }
        }

        private void Sold(double coins)
        {
            if (coins > 0) _session.Notify(_session.Loc.Format("event.sold", Money(coins)), NotificationKind.Success);
            _dirty = true;
        }

        private void Report(PurchaseResult result)
        {
            if (result == PurchaseResult.Ok) return;
            string key = result == PurchaseResult.NotEnoughCoins ? "purchase.not_enough" : "purchase.unavailable";
            _session.Notify(_session.Loc.Get(key), NotificationKind.Warning);
        }

        private string Money(double coins)
        {
            var nf = _session.Loc.Numbers;
            return coins < 1_000_000 ? nf.Grouped((long)Math.Floor(coins)) : nf.Compact(coins);
        }

        // ------------------------------------------------------------------ builders

        private void AddRow(Func<Row, bool> refresh, Action onClick)
        {
            var bg = NewImage(_content, "Row", RowColor, false);
            var h = bg.gameObject.AddComponent<HorizontalLayoutGroup>();
            h.padding = new RectOffset(18, 14, 10, 10);
            h.spacing = 16;
            h.childAlignment = TextAnchor.MiddleLeft;
            h.childControlWidth = true;
            h.childControlHeight = true;
            h.childForceExpandWidth = false;
            h.childForceExpandHeight = false;
            var le = bg.gameObject.AddComponent<LayoutElement>();
            le.minHeight = 86;

            var info = new GameObject("Info", typeof(RectTransform));
            info.transform.SetParent(bg.transform, false);
            var iv = info.AddComponent<VerticalLayoutGroup>();
            iv.spacing = 2;
            iv.childControlWidth = true;
            iv.childControlHeight = true;
            iv.childForceExpandWidth = true;
            iv.childForceExpandHeight = false;
            Flex(info, 1);

            var row = new Row { Root = bg.gameObject, Refresh = refresh };
            row.Name = NewLabel((RectTransform)info.transform, "Name", 30, FontStyles.Bold, TextAlignmentOptions.Left, Color.white);
            row.Detail = NewLabel((RectTransform)info.transform, "Detail", 22, FontStyles.Normal, TextAlignmentOptions.Left, Muted);
            row.Price = NewLabel((RectTransform)bg.transform, "Price", 28, FontStyles.Bold, TextAlignmentOptions.Right, Gold);
            var priceLe = row.Price.gameObject.AddComponent<LayoutElement>();
            priceLe.preferredWidth = _vertical ? 170 : 230;

            var (img, label) = NewButton((RectTransform)bg.transform, "Action", onClick);
            var ble = img.gameObject.AddComponent<LayoutElement>();
            ble.preferredWidth = _vertical ? 190 : 220;
            ble.preferredHeight = 62;
            row.ButtonImage = img;
            row.Button = img.GetComponent<Button>();
            row.ButtonLabel = label;
            _rows.Add(row);
        }

        private void AddInfoRow(Action<Row> refresh)
        {
            var bg = NewImage(_content, "Info", HeaderRowColor, false);
            var v = bg.gameObject.AddComponent<VerticalLayoutGroup>();
            v.padding = new RectOffset(18, 18, 10, 10);
            v.childControlWidth = true;
            v.childControlHeight = true;
            v.childForceExpandWidth = true;
            v.childForceExpandHeight = false;
            var row = new Row { Root = bg.gameObject };
            row.Name = NewLabel(bg.rectTransform, "Name", 30, FontStyles.Bold, TextAlignmentOptions.Left, Gold);
            row.Detail = NewLabel(bg.rectTransform, "Detail", 22, FontStyles.Normal, TextAlignmentOptions.Left, Muted);
            row.Refresh = r =>
            {
                refresh(r);
                return false;
            };
            _rows.Add(row);
        }

        private void AddHeaderRow(string text)
        {
            var label = NewLabel(_content, "Header", 26, FontStyles.Bold, TextAlignmentOptions.Left, Gold);
            label.text = text.ToUpperInvariant();
            var le = label.gameObject.AddComponent<LayoutElement>();
            le.minHeight = 44;
            _rows.Add(new Row { Root = label.gameObject, Refresh = r => false });
        }

        private static RectTransform NewRow(RectTransform parent, string name, float height, float spacing)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var h = go.AddComponent<HorizontalLayoutGroup>();
            h.spacing = spacing;
            h.childControlWidth = true;
            h.childControlHeight = true;
            h.childForceExpandWidth = false;
            h.childForceExpandHeight = true;
            var le = go.AddComponent<LayoutElement>();
            le.minHeight = height;
            le.preferredHeight = height;
            return (RectTransform)go.transform;
        }

        private static (Image, TextMeshProUGUI) NewButton(RectTransform parent, string name, Action onClick)
        {
            var img = NewImage(parent, name, ButtonColor, true);
            var button = img.gameObject.AddComponent<Button>();
            button.targetGraphic = img;
            button.onClick.AddListener(() => onClick());
            var label = NewLabel(img.rectTransform, "Label", 26, FontStyles.Bold, TextAlignmentOptions.Center, new Color(0.08f, 0.08f, 0.1f));
            Stretch(label.rectTransform);
            return (img, label);
        }

        private static Image NewImage(Transform parent, string name, Color color, bool raycast)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var img = go.AddComponent<Image>();
            img.color = color;
            img.raycastTarget = raycast;
            return img;
        }

        private static TextMeshProUGUI NewLabel(RectTransform parent, string name, float size, FontStyles style, TextAlignmentOptions align, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var t = go.AddComponent<TextMeshProUGUI>();
            t.fontSize = size;
            t.fontStyle = style;
            t.alignment = align;
            t.color = color;
            t.raycastTarget = false;
            t.richText = true;
            return t;
        }

        private static void Flex(GameObject go, float weight)
        {
            if (!go.TryGetComponent(out LayoutElement le)) le = go.AddComponent<LayoutElement>(); // no '??' on Unity objects
            le.flexibleWidth = weight;
        }

        private static void Stretch(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
        }
    }
}
