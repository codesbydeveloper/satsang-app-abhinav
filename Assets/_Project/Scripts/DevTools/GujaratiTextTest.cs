using SatsangSpark.UI;
using UnityEngine;
using UnityEngine.UIElements;
using FontAsset = UnityEngine.TextCore.Text.FontAsset;

namespace SatsangSpark.DevTools
{
    /// <summary>
    /// Week-1 Gujarati rendering check (GujaratiTest.unity). Shows the sample lines in Regular and Bold,
    /// with a button that switches UI Toolkit between the Advanced (HarfBuzz) and Standard text generators.
    /// Development tool only: not part of any shipped screen.
    /// </summary>
    [RequireComponent(typeof(UIDocument))]
    public class GujaratiTextTest : MonoBehaviour
    {
        public static readonly string[] SampleLines =
        {
            "ક્ષ  શ્રી  જ્ઞ  દ્વ  ત્ર",
            "સ્વામિનારાયણ",
            "ધર્મ  કૃષ્ણ  ભક્તિ",
            "શિક્ષાપત્રી",
            "મુક્તાનંદ સ્વામી",
            "જય સ્વામિનારાયણ",
            "Satsang Spark – Learn, Play, Grow",
            "Sabha 1: સ્વામિનારાયણ ભગવાન",
        };

        const float FontSize = 48f;

        [Tooltip("Noto Sans Regular (its fallback list contains Noto Sans Gujarati Regular).")]
        [SerializeField] FontAsset regularFont;
        [Tooltip("Noto Sans Bold (its fallback list contains Noto Sans Gujarati Bold).")]
        [SerializeField] FontAsset boldFont;

        TextGeneratorType _generator = TextGeneratorType.Advanced;
        VisualElement _safeRoot;
        Label _status;
        Button _toggle;
        Rect _lastSafeArea;
        Vector2Int _lastScreen;

        public void SetFonts(FontAsset regular, FontAsset bold)
        {
            regularFont = regular;
            boldFont = bold;
        }

        void OnEnable()
        {
            var root = GetComponent<UIDocument>().rootVisualElement;
            root.Clear();
            root.style.backgroundColor = Color.white;

            _safeRoot = new VisualElement { name = "safe-area" };
            _safeRoot.style.flexGrow = 1;
            root.Add(_safeRoot);

            _toggle = new Button(ToggleGenerator) { name = "generator-toggle" };
            _toggle.style.height = 120;
            _toggle.style.fontSize = 44;
            _toggle.style.marginTop = 16;
            _toggle.style.marginLeft = 24;
            _toggle.style.marginRight = 24;
            _safeRoot.Add(_toggle);

            _status = new Label { name = "status" };
            _status.style.fontSize = 26;
            _status.style.color = new Color(0.35f, 0.35f, 0.35f);
            _status.style.marginLeft = 24;
            _status.style.marginRight = 24;
            _status.style.whiteSpace = WhiteSpace.Normal;
            _safeRoot.Add(_status);

            var scroll = new ScrollView(ScrollViewMode.Vertical);
            scroll.style.flexGrow = 1;
            _safeRoot.Add(scroll);

            AddSection(scroll, "Regular", regularFont);
            AddSection(scroll, "Bold", boldFont);

            root.RegisterCallback<GeometryChangedEvent>(_ => RefreshSafeArea(force: true));
            ApplyGenerator();
        }

        void AddSection(VisualElement parent, string title, FontAsset font)
        {
            var heading = new Label(title);
            heading.style.fontSize = 30;
            heading.style.color = new Color(0.55f, 0.25f, 0f);
            heading.style.marginTop = 24;
            heading.style.marginLeft = 24;
            ApplyFont(heading, regularFont);
            parent.Add(heading);

            foreach (var line in SampleLines)
            {
                var label = new Label(line);
                label.style.fontSize = FontSize;
                label.style.color = Color.black;
                label.style.whiteSpace = WhiteSpace.Normal;
                label.style.paddingLeft = 24;
                label.style.paddingRight = 24;
                label.style.paddingTop = 8;
                label.style.paddingBottom = 8;
                label.style.borderBottomWidth = 1;
                label.style.borderBottomColor = new Color(0.9f, 0.9f, 0.9f);
                ApplyFont(label, font);
                parent.Add(label);
            }
        }

        static void ApplyFont(VisualElement element, FontAsset font)
        {
            if (font != null) element.style.unityFontDefinition = FontDefinition.FromSDFFont(font);
        }

        void ToggleGenerator()
        {
            _generator = _generator == TextGeneratorType.Advanced ? TextGeneratorType.Standard : TextGeneratorType.Advanced;
            ApplyGenerator();
        }

        void ApplyGenerator()
        {
            // Set on every text element rather than relying on inheritance, so the switch is unambiguous.
            _safeRoot.Query<TextElement>().ForEach(t => t.style.unityTextGenerator = _generator);
            _toggle.text = _generator == TextGeneratorType.Advanced
                ? "Advanced  (tap for Standard)"
                : "Standard  (tap for Advanced)";
            UpdateStatus();
        }

        void Update() => RefreshSafeArea(force: false);

        void RefreshSafeArea(bool force)
        {
            var screen = new Vector2Int(Screen.width, Screen.height);
            if (!force && Screen.safeArea == _lastSafeArea && screen == _lastScreen) return;
            _lastSafeArea = Screen.safeArea;
            _lastScreen = screen;
            SafeArea.Apply(_safeRoot);
            UpdateStatus();
        }

        void UpdateStatus()
        {
            if (_status == null) return;
            var s = Screen.safeArea;
            _status.text = $"Text generator: {_generator}   |   Screen {Screen.width}×{Screen.height}   |   " +
                           $"Safe area x{s.x:0} y{s.y:0} {s.width:0}×{s.height:0}   |   App {Application.version}";
        }
    }
}
