using System;
using UnityEngine;

namespace RepoDink
{
    public class DinkCustomizerUI : MonoBehaviour
    {
        public static DinkCustomizerUI Instance { get; private set; }
        public static int PreviewLevel { get; set; }
        public static bool PreviewSelfOpacity { get; set; }

        private const float WindowWidth = 340f;
        private const float WindowHeight = 620f;
        private const int SvTexSize = 128;

        private static readonly string[] CursorBitmap =
        {
            "#...................",
            "##..................",
            "#W#.................",
            "#WW#................",
            "#WWW#...............",
            "#WWWW#..............",
            "#WWWWW#.............",
            "#WWWWWW#............",
            "#WWWWWWW#...........",
            "#WWWWWWWW#..........",
            "#WWWWWWWWW#.........",
            "#WWWWWWWWWW#........",
            "#WWWWWWW#####.......",
            "#WWWWWW#............",
            "#WWW#WW#............",
            "#WW#.#WW#...........",
            "#W#..#WW#...........",
            "##....#WW#..........",
            "#.....#WW#..........",
            ".......#WW#.........",
            ".......###..........",
            "....................",
            "....................",
            "...................."
        };

        private static readonly string[] SwatchHexes =
        {
            "#E8B298",
            "#F285A6",
            "#E86F51",
            "#F4C430",
            "#76D645",
            "#4CC9F0",
            "#9B5DE5",
            "#2E2E36"
        };

        private static readonly Color[] SwatchColors =
        {
            new Color(0.910f, 0.698f, 0.596f, 1f),
            new Color(0.949f, 0.522f, 0.651f, 1f),
            new Color(0.910f, 0.435f, 0.318f, 1f),
            new Color(0.957f, 0.769f, 0.188f, 1f),
            new Color(0.463f, 0.839f, 0.271f, 1f),
            new Color(0.298f, 0.788f, 0.941f, 1f),
            new Color(0.608f, 0.365f, 0.898f, 1f),
            new Color(0.180f, 0.180f, 0.212f, 1f)
        };

        private bool _isOpen;
        private bool _editingTip;
        private float _hue = 0.05f;
        private float _sat = 0.35f;
        private float _val = 0.91f;
        private float _svGeneratedHue = -1f;
        private bool _draggingSv;
        private bool _draggingHue;
        private bool _draggingWindow;
        private Vector2 _dragGrabOffset;

        private Texture2D _svTexture;
        private Texture2D _hueTexture;
        private Texture2D _bgTex;
        private Texture2D _panelTex;
        private Texture2D _swatchTex;
        private Texture2D _whiteTex;
        private Texture2D _cursorTex;
        private Texture2D[] _quickSwatchTexes;

        private bool _stylesReady;
        private GUIStyle _windowStyle;
        private GUIStyle _titleStyle;
        private GUIStyle _sectionStyle;
        private GUIStyle _labelStyle;
        private GUIStyle _smallLabelStyle;
        private GUIStyle _buttonStyle;
        private GUIStyle _activeButtonStyle;
        private GUIStyle _toggleButtonStyle;

        private Rect _windowRect;
        private bool _windowInitialized;
        private Vector2 _scrollPos;

        private void Awake()
        {
            Instance = this;
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }

            DestroyTex(ref _svTexture);
            DestroyTex(ref _hueTexture);
            DestroyTex(ref _bgTex);
            DestroyTex(ref _panelTex);
            DestroyTex(ref _swatchTex);
            DestroyTex(ref _whiteTex);
            DestroyTex(ref _cursorTex);

            if (_quickSwatchTexes != null)
            {
                for (int i = 0; i < _quickSwatchTexes.Length; i++)
                {
                    DestroyTex(ref _quickSwatchTexes[i]);
                }
            }
        }

        private static void DestroyTex(ref Texture2D tex)
        {
            if (tex != null)
            {
                Destroy(tex);
                tex = null;
            }
        }

        private void Update()
        {
            DinkCosmeticSync.Tick();

            if (Input.GetKeyDown(DinkConfig.CustomizerHotkey.Value))
            {
                if (_isOpen)
                {
                    CloseWindow();
                }
                else
                {
                    OpenWindow();
                }
            }

            if (_isOpen)
            {
                SemiFunc.CursorUnlock(0.15f);
                MenuCursor.instance?.Show();
            }
        }

        public void OpenWindow()
        {
            _isOpen = true;
            SyncHsvFromConfig();
        }

        public void CloseWindow()
        {
            _isOpen = false;
            _draggingSv = false;
            _draggingHue = false;
            _draggingWindow = false;
            DinkPlugin.Instance?.Config.Save();
            DinkCosmeticSync.BroadcastLocalSettings(requestOthers: false);
        }

        private void SyncHsvFromConfig()
        {
            string hex = _editingTip
                ? DinkConfig.CustomTipColorHex.Value
                : DinkConfig.CustomShaftColorHex.Value;

            if (!ColorUtility.TryParseHtmlString(hex, out Color color))
            {
                color = new Color(0.91f, 0.70f, 0.60f, 1f);
            }

            Color.RGBToHSV(color, out _hue, out _sat, out _val);
            EnsureSvTextureUpToDate();
        }

        private void OnGUI()
        {
            GUI.depth = -1000;
            EnsureTextures();
            EnsureStyles();

            if (!_windowInitialized)
            {
                float x = Mathf.Max(16f, Screen.width - WindowWidth - 20f);
                float y = Mathf.Max(20f, (Screen.height - WindowHeight) * 0.5f);
                _windowRect = new Rect(x, y, WindowWidth, WindowHeight);
                _windowInitialized = true;
            }

            Rect floatingBtnRect = default;
            bool showFloatingButton = false;

            if (!_isOpen)
            {
                if (IsMenuOrPreviewActive())
                {
                    showFloatingButton = true;
                    float btnW = 175f;
                    float btnH = 30f;
                    floatingBtnRect = new Rect(Screen.width - btnW - 18f, 18f, btnW, btnH);
                    if (GUI.Button(floatingBtnRect, $"Dink Customizer ({DinkConfig.CustomizerHotkey.Value})", _activeButtonStyle))
                    {
                        OpenWindow();
                    }
                }
            }
            else
            {
                _windowRect.x = Mathf.Clamp(_windowRect.x, 0f, Mathf.Max(0f, Screen.width - _windowRect.width));
                _windowRect.y = Mathf.Clamp(_windowRect.y, 0f, Mathf.Max(0f, Screen.height - _windowRect.height));

                Rect titleBarRect = new Rect(_windowRect.x, _windowRect.y, _windowRect.width, 30f);
                HandleWindowDrag(titleBarRect);

                GUI.Box(_windowRect, GUIContent.none, _windowStyle);

                Rect innerRect = new Rect(_windowRect.x + 10f, _windowRect.y + 8f, _windowRect.width - 20f, _windowRect.height - 16f);
                GUILayout.BeginArea(innerRect);
                GUILayout.Label("Dink Customizer", _titleStyle);
                DrawWindowContents();
                GUILayout.EndArea();
            }

            DrawCursorOverlay(showFloatingButton, floatingBtnRect);
        }

        private void HandleWindowDrag(Rect titleBarRect)
        {
            Event e = Event.current;
            if (e == null)
            {
                return;
            }

            if (e.type == EventType.MouseDown && e.button == 0 && titleBarRect.Contains(e.mousePosition))
            {
                _draggingWindow = true;
                _dragGrabOffset = e.mousePosition - new Vector2(_windowRect.x, _windowRect.y);
                e.Use();
            }
            else if (e.type == EventType.MouseUp && e.button == 0)
            {
                _draggingWindow = false;
            }
            else if (_draggingWindow && e.type == EventType.MouseDrag)
            {
                _windowRect.x = Mathf.Clamp(e.mousePosition.x - _dragGrabOffset.x, 0f, Mathf.Max(0f, Screen.width - _windowRect.width));
                _windowRect.y = Mathf.Clamp(e.mousePosition.y - _dragGrabOffset.y, 0f, Mathf.Max(0f, Screen.height - _windowRect.height));
                e.Use();
            }
        }

        private void DrawCursorOverlay(bool showFloatingButton, Rect floatingBtnRect)
        {
            Event e = Event.current;
            if (e == null || e.type != EventType.Repaint || _cursorTex == null || Cursor.visible)
            {
                return;
            }

            Vector2 mousePos = e.mousePosition;
            bool overOpenPanel = _isOpen && (_windowRect.Contains(mousePos) || _draggingWindow || _draggingSv || _draggingHue || MenuCursor.instance == null);
            bool overFloatingBtn = !_isOpen && showFloatingButton && floatingBtnRect.Contains(mousePos);

            if (overOpenPanel || overFloatingBtn)
            {
                GUI.DrawTexture(new Rect(mousePos.x, mousePos.y, _cursorTex.width, _cursorTex.height), _cursorTex);
            }
        }

        private static bool IsMenuOrPreviewActive()
        {
            if (PlayerAvatarMenu.instance != null && PlayerAvatarMenu.instance.gameObject.activeInHierarchy)
            {
                return true;
            }

            MenuManager mm = MenuManager.instance;
            if (mm == null)
            {
                return false;
            }

            switch (mm.currentMenuPageIndex)
            {
                case MenuPageIndex.Main:
                case MenuPageIndex.Escape:
                case MenuPageIndex.Lobby:
                case MenuPageIndex.Color:
                case MenuPageIndex.Cosmetics:
                    return true;
                default:
                    return false;
            }
        }

        private void DrawWindowContents()
        {
            GUILayout.Space(4f);
            _scrollPos = GUILayout.BeginScrollView(_scrollPos, GUILayout.ExpandHeight(true));

            DrawPreviewControlsSection();
            GUILayout.Space(8f);
            DrawColorSection();
            GUILayout.Space(8f);
            DrawAnchorSection();
            GUILayout.Space(8f);
            DrawOpacitySection();

            GUILayout.EndScrollView();
            GUILayout.Space(6f);

            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Save & Sync", _activeButtonStyle, GUILayout.Height(28f)))
            {
                DinkPlugin.Instance?.Config.Save();
                DinkCosmeticSync.BroadcastLocalSettings(requestOthers: false);
            }
            if (GUILayout.Button("Close", _buttonStyle, GUILayout.Height(28f), GUILayout.Width(82f)))
            {
                CloseWindow();
            }
            GUILayout.EndHorizontal();
        }

        private void DrawPreviewControlsSection()
        {
            GUILayout.BeginVertical(_panelTex != null ? _sectionStyle : GUI.skin.box);
            GUILayout.Label("Live 3D Preview", _labelStyle);

            PlayerAvatarMenu avatarMenu = PlayerAvatarMenu.instance;
            bool hasPreview = avatarMenu != null && avatarMenu.gameObject.activeInHierarchy;

            if (hasPreview)
            {
                GUILayout.BeginHorizontal();
                if (GUILayout.Button("< Rotate Left", _buttonStyle, GUILayout.Height(24f)))
                {
                    avatarMenu.Rotate(new Vector3(0f, 35f, 0f));
                }
                if (GUILayout.Button("Rotate Right >", _buttonStyle, GUILayout.Height(24f)))
                {
                    avatarMenu.Rotate(new Vector3(0f, -35f, 0f));
                }
                GUILayout.EndHorizontal();

                GUILayout.Space(4f);
                GUILayout.Label($"Preview Upgrade Length: Lv.{PreviewLevel}", _smallLabelStyle);
                float rawLv = GUILayout.HorizontalSlider(PreviewLevel, 0f, 8f);
                PreviewLevel = Mathf.RoundToInt(rawLv);
            }
            else if (MenuManager.instance != null)
            {
                MenuPageIndex page = MenuManager.instance.currentMenuPageIndex;
                if (page == MenuPageIndex.Main || page == MenuPageIndex.Lobby || page == MenuPageIndex.Escape)
                {
                    if (GUILayout.Button("Open Cosmetics 3D Preview", _activeButtonStyle, GUILayout.Height(26f)))
                    {
                        MenuManager.instance.PageOpen(MenuPageIndex.Cosmetics, false);
                    }
                }
                else
                {
                    GUILayout.Label("Changes update live on your character.", _smallLabelStyle);
                }
            }

            GUILayout.EndVertical();
        }

        private void DrawColorSection()
        {
            GUILayout.BeginVertical(_sectionStyle);
            GUILayout.Label("Color (Per-Player Cosmetic)", _labelStyle);

            DinkColorMode currentMode = DinkConfig.ColorMode.Value;
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Flesh Tone", currentMode == DinkColorMode.FleshTone ? _activeButtonStyle : _buttonStyle, GUILayout.Height(24f)))
            {
                SetColorMode(DinkColorMode.FleshTone);
            }
            if (GUILayout.Button("Match Player", currentMode == DinkColorMode.MatchPlayerColor ? _activeButtonStyle : _buttonStyle, GUILayout.Height(24f)))
            {
                SetColorMode(DinkColorMode.MatchPlayerColor);
            }
            if (GUILayout.Button("Custom", currentMode == DinkColorMode.CustomColor ? _activeButtonStyle : _buttonStyle, GUILayout.Height(24f)))
            {
                SetColorMode(DinkColorMode.CustomColor);
            }
            GUILayout.EndHorizontal();

            GUILayout.Space(6f);

            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Shaft Color", !_editingTip ? _activeButtonStyle : _buttonStyle, GUILayout.Height(22f)))
            {
                if (_editingTip)
                {
                    _editingTip = false;
                    SyncHsvFromConfig();
                }
            }
            if (GUILayout.Button("Tip Color", _editingTip ? _activeButtonStyle : _buttonStyle, GUILayout.Height(22f)))
            {
                if (!_editingTip)
                {
                    _editingTip = true;
                    SyncHsvFromConfig();
                }
            }
            GUILayout.EndHorizontal();

            bool autoTint = GUILayout.Toggle(DinkConfig.AutoTintTip.Value, " Auto-tint tip from shaft", _toggleButtonStyle);
            if (autoTint != DinkConfig.AutoTintTip.Value)
            {
                DinkConfig.AutoTintTip.Value = autoTint;
                if (autoTint && !_editingTip)
                {
                    ApplyHsvToConfig();
                }
            }

            GUILayout.Space(4f);
            EnsureSvTextureUpToDate();

            // 2D Saturation x Value Picker + Preview Swatch
            GUILayout.BeginHorizontal();
            Rect svRect = GUILayoutUtility.GetRect(220f, 124f, GUILayout.Width(220f), GUILayout.Height(124f));
            GUI.DrawTexture(svRect, _svTexture, ScaleMode.StretchToFill);
            DrawSvCrosshair(svRect);
            HandleSvInput(svRect);

            GUILayout.Space(8f);
            GUILayout.BeginVertical();
            Color activeColor = Color.HSVToRGB(_hue, _sat, _val);
            SetSolidTextureColor(_swatchTex, activeColor);
            Rect swatchRect = GUILayoutUtility.GetRect(68f, 68f, GUILayout.Width(68f), GUILayout.Height(68f));
            GUI.DrawTexture(swatchRect, _swatchTex);
            GUILayout.Space(4f);
            GUILayout.Label("#" + ColorUtility.ToHtmlStringRGB(activeColor), _smallLabelStyle);
            GUILayout.EndVertical();
            GUILayout.EndHorizontal();

            GUILayout.Space(6f);

            // Hue Bar
            Rect hueRect = GUILayoutUtility.GetRect(298f, 18f, GUILayout.ExpandWidth(true), GUILayout.Height(18f));
            GUI.DrawTexture(hueRect, _hueTexture, ScaleMode.StretchToFill);
            DrawHueIndicator(hueRect);
            HandleHueInput(hueRect);

            GUILayout.Space(6f);

            // Quick Swatch Row
            GUILayout.BeginHorizontal();
            for (int i = 0; i < SwatchColors.Length; i++)
            {
                Rect r = GUILayoutUtility.GetRect(28f, 22f, GUILayout.Width(28f), GUILayout.Height(22f));
                GUI.DrawTexture(r, _quickSwatchTexes[i]);
                if (GUI.Button(r, GUIContent.none, GUIStyle.none))
                {
                    Color c = SwatchColors[i];
                    Color.RGBToHSV(c, out _hue, out _sat, out _val);
                    EnsureSvTextureUpToDate();
                    ApplyHexDirect(SwatchHexes[i]);
                }
                GUILayout.Space(4f);
            }
            GUILayout.EndHorizontal();

            GUILayout.EndVertical();
        }

        private void DrawAnchorSection()
        {
            GUILayout.BeginVertical(_sectionStyle);
            GUILayout.Label("Anchor Position (Live)", _labelStyle);

            float ox = DinkConfig.AnchorOffsetX.Value;
            float oy = DinkConfig.AnchorOffsetY.Value;
            float oz = DinkConfig.AnchorOffsetZ.Value;

            GUILayout.Label($"Left / Right (X): {ox:+0.000;-0.000;0.000} m", _smallLabelStyle);
            float newOx = GUILayout.HorizontalSlider(ox, -0.35f, 0.35f);

            GUILayout.Label($"Up / Down (Y): {oy:+0.000;-0.000;0.000} m", _smallLabelStyle);
            float newOy = GUILayout.HorizontalSlider(oy, -0.45f, 0.45f);

            GUILayout.Label($"Back / Forward (Z): {oz:+0.000;-0.000;0.000} m", _smallLabelStyle);
            float newOz = GUILayout.HorizontalSlider(oz, -0.35f, 0.35f);

            if (Math.Abs(newOx - ox) > 0.0005f || Math.Abs(newOy - oy) > 0.0005f || Math.Abs(newOz - oz) > 0.0005f)
            {
                DinkConfig.AnchorOffsetX.Value = newOx;
                DinkConfig.AnchorOffsetY.Value = newOy;
                DinkConfig.AnchorOffsetZ.Value = newOz;
                PlayerDinkVisual.ForceRefreshAllLocalVisuals();
                DinkCosmeticSync.MarkLocalDirty();
            }

            GUILayout.Space(4f);
            if (GUILayout.Button("Reset Anchor to Lower-Front Center", _buttonStyle, GUILayout.Height(22f)))
            {
                DinkConfig.AnchorOffsetX.Value = 0f;
                DinkConfig.AnchorOffsetY.Value = 0f;
                DinkConfig.AnchorOffsetZ.Value = 0f;
                PlayerDinkVisual.ForceRefreshAllLocalVisuals();
                DinkCosmeticSync.MarkLocalDirty();
            }

            GUILayout.EndVertical();
        }

        private void DrawOpacitySection()
        {
            GUILayout.BeginVertical(_sectionStyle);
            float opacity = DinkConfig.VisibleInFirstPerson.Value
                ? Mathf.Clamp01(DinkConfig.SelfOpacity.Value)
                : 0f;
            int pct = Mathf.RoundToInt(opacity * 100f);

            GUILayout.Label($"Self Opacity (Only For You): {pct}%", _labelStyle);
            GUILayout.Label("Other players always see your dink at 100%.", _smallLabelStyle);

            float newOpacity = GUILayout.HorizontalSlider(opacity, 0f, 1f);
            if (Math.Abs(newOpacity - opacity) > 0.002f)
            {
                SetSelfOpacity(newOpacity);
            }

            GUILayout.BeginHorizontal();
            if (GUILayout.Button("0% (Hidden for Me)", _buttonStyle, GUILayout.Height(22f)))
            {
                SetSelfOpacity(0f);
            }
            if (GUILayout.Button("50%", _buttonStyle, GUILayout.Height(22f), GUILayout.Width(52f)))
            {
                SetSelfOpacity(0.5f);
            }
            if (GUILayout.Button("100%", _buttonStyle, GUILayout.Height(22f), GUILayout.Width(58f)))
            {
                SetSelfOpacity(1f);
            }
            GUILayout.EndHorizontal();

            PreviewSelfOpacity = GUILayout.Toggle(PreviewSelfOpacity, " Preview self opacity on menu 3D model", _toggleButtonStyle);
            GUILayout.EndVertical();
        }

        private static void SetSelfOpacity(float value)
        {
            float clamped = Mathf.Clamp01(value);
            DinkConfig.SelfOpacity.Value = clamped;
            DinkConfig.VisibleInFirstPerson.Value = clamped > 0.01f;
            PlayerDinkVisual.ForceRefreshAllLocalVisuals();
        }

        private static void SetColorMode(DinkColorMode mode)
        {
            if (DinkConfig.ColorMode.Value != mode)
            {
                DinkConfig.ColorMode.Value = mode;
                PlayerDinkVisual.ForceRefreshAllLocalVisuals();
                DinkCosmeticSync.MarkLocalDirty();
            }
        }

        private void HandleSvInput(Rect svRect)
        {
            Event e = Event.current;
            if (e == null)
            {
                return;
            }

            if (e.type == EventType.MouseDown && e.button == 0 && svRect.Contains(e.mousePosition))
            {
                _draggingSv = true;
            }
            else if (e.type == EventType.MouseUp && e.button == 0)
            {
                _draggingSv = false;
            }

            if (_draggingSv && (e.type == EventType.MouseDown || e.type == EventType.MouseDrag))
            {
                float nx = Mathf.InverseLerp(svRect.xMin, svRect.xMax, e.mousePosition.x);
                float ny = Mathf.InverseLerp(svRect.yMax, svRect.yMin, e.mousePosition.y);
                _sat = Mathf.Clamp01(nx);
                _val = Mathf.Clamp01(ny);
                ApplyHsvToConfig();
                e.Use();
            }
        }

        private void HandleHueInput(Rect hueRect)
        {
            Event e = Event.current;
            if (e == null)
            {
                return;
            }

            if (e.type == EventType.MouseDown && e.button == 0 && hueRect.Contains(e.mousePosition))
            {
                _draggingHue = true;
            }
            else if (e.type == EventType.MouseUp && e.button == 0)
            {
                _draggingHue = false;
            }

            if (_draggingHue && (e.type == EventType.MouseDown || e.type == EventType.MouseDrag))
            {
                _hue = Mathf.Clamp01(Mathf.InverseLerp(hueRect.xMin, hueRect.xMax, e.mousePosition.x));
                EnsureSvTextureUpToDate();
                ApplyHsvToConfig();
                e.Use();
            }
        }

        private void DrawSvCrosshair(Rect svRect)
        {
            float px = Mathf.Lerp(svRect.xMin, svRect.xMax, _sat);
            float py = Mathf.Lerp(svRect.yMax, svRect.yMin, _val);
            GUI.DrawTexture(new Rect(px - 4f, py - 4f, 8f, 8f), _whiteTex);
        }

        private void DrawHueIndicator(Rect hueRect)
        {
            float px = Mathf.Lerp(hueRect.xMin, hueRect.xMax, _hue);
            GUI.DrawTexture(new Rect(px - 2f, hueRect.yMin - 1f, 4f, hueRect.height + 2f), _whiteTex);
        }

        private void ApplyHsvToConfig()
        {
            Color chosen = Color.HSVToRGB(_hue, _sat, _val);
            string hex = "#" + ColorUtility.ToHtmlStringRGB(chosen);
            ApplyHexDirect(hex);
        }

        private void ApplyHexDirect(string hex)
        {
            DinkConfig.ColorMode.Value = DinkColorMode.CustomColor;

            if (_editingTip)
            {
                DinkConfig.CustomTipColorHex.Value = hex;
            }
            else
            {
                DinkConfig.CustomShaftColorHex.Value = hex;
                if (DinkConfig.AutoTintTip.Value && ColorUtility.TryParseHtmlString(hex, out Color shaft))
                {
                    Color tip = Color.Lerp(shaft, new Color(1f, 0.72f, 0.78f, 1f), 0.28f);
                    DinkConfig.CustomTipColorHex.Value = "#" + ColorUtility.ToHtmlStringRGB(tip);
                }
            }

            PlayerDinkVisual.ForceRefreshAllLocalVisuals();
            DinkCosmeticSync.MarkLocalDirty();
        }

        private void EnsureSvTextureUpToDate()
        {
            if (_svTexture == null)
            {
                _svTexture = new Texture2D(SvTexSize, SvTexSize, TextureFormat.RGBA32, false);
                _svTexture.wrapMode = TextureWrapMode.Clamp;
            }

            if (Mathf.Abs(_svGeneratedHue - _hue) < 0.002f)
            {
                return;
            }

            _svGeneratedHue = _hue;
            Color[] pixels = new Color[SvTexSize * SvTexSize];
            for (int y = 0; y < SvTexSize; y++)
            {
                float v = (float)y / (SvTexSize - 1);
                for (int x = 0; x < SvTexSize; x++)
                {
                    float s = (float)x / (SvTexSize - 1);
                    pixels[y * SvTexSize + x] = Color.HSVToRGB(_hue, s, v);
                }
            }

            _svTexture.SetPixels(pixels);
            _svTexture.Apply();
        }

        private void EnsureTextures()
        {
            if (_bgTex == null)
            {
                _bgTex = MakeSolidTexture(new Color(0.08f, 0.07f, 0.14f, 0.98f));
            }

            if (_panelTex == null)
            {
                _panelTex = MakeSolidTexture(new Color(0.13f, 0.11f, 0.21f, 0.92f));
            }

            if (_swatchTex == null)
            {
                _swatchTex = MakeSolidTexture(Color.white);
            }

            if (_whiteTex == null)
            {
                _whiteTex = MakeSolidTexture(Color.white);
            }

            if (_hueTexture == null)
            {
                _hueTexture = new Texture2D(256, 1, TextureFormat.RGBA32, false);
                _hueTexture.wrapMode = TextureWrapMode.Clamp;
                Color[] cols = new Color[256];
                for (int i = 0; i < 256; i++)
                {
                    cols[i] = Color.HSVToRGB(i / 255f, 1f, 1f);
                }
                _hueTexture.SetPixels(cols);
                _hueTexture.Apply();
            }

            if (_quickSwatchTexes == null)
            {
                _quickSwatchTexes = new Texture2D[SwatchColors.Length];
                for (int i = 0; i < SwatchColors.Length; i++)
                {
                    _quickSwatchTexes[i] = MakeSolidTexture(SwatchColors[i]);
                }
            }

            if (_cursorTex == null)
            {
                _cursorTex = BuildCursorTexture();
            }
        }

        private static Texture2D BuildCursorTexture()
        {
            int h = CursorBitmap.Length;
            int w = CursorBitmap[0].Length;
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            tex.filterMode = FilterMode.Point;
            tex.wrapMode = TextureWrapMode.Clamp;

            Color clear = new Color(0f, 0f, 0f, 0f);
            Color outline = new Color(0.05f, 0.05f, 0.08f, 1f);
            Color fill = Color.white;

            for (int row = 0; row < h; row++)
            {
                string line = CursorBitmap[row];
                int y = h - 1 - row;
                for (int x = 0; x < w; x++)
                {
                    char ch = line[x];
                    tex.SetPixel(x, y, ch == '#' ? outline : (ch == 'W' ? fill : clear));
                }
            }

            tex.Apply();
            return tex;
        }

        private static Texture2D MakeSolidTexture(Color color)
        {
            Texture2D tex = new Texture2D(1, 1, TextureFormat.RGBA32, false);
            tex.SetPixel(0, 0, color);
            tex.Apply();
            return tex;
        }

        private static void SetSolidTextureColor(Texture2D tex, Color color)
        {
            if (tex == null)
            {
                return;
            }

            tex.SetPixel(0, 0, color);
            tex.Apply();
        }

        private void EnsureStyles()
        {
            if (_stylesReady)
            {
                return;
            }

            _stylesReady = true;

            _windowStyle = new GUIStyle(GUI.skin.box);
            _windowStyle.normal.background = _bgTex;

            _titleStyle = new GUIStyle(GUI.skin.label);
            _titleStyle.fontSize = 14;
            _titleStyle.fontStyle = FontStyle.Bold;
            _titleStyle.alignment = TextAnchor.MiddleCenter;
            _titleStyle.normal.textColor = new Color(1f, 0.85f, 0.92f, 1f);

            _sectionStyle = new GUIStyle(GUI.skin.box);
            _sectionStyle.normal.background = _panelTex;
            _sectionStyle.padding = new RectOffset(8, 8, 8, 8);

            _labelStyle = new GUIStyle(GUI.skin.label);
            _labelStyle.fontStyle = FontStyle.Bold;
            _labelStyle.normal.textColor = new Color(1f, 0.88f, 0.93f, 1f);

            _smallLabelStyle = new GUIStyle(GUI.skin.label);
            _smallLabelStyle.fontSize = 12;
            _smallLabelStyle.normal.textColor = new Color(0.86f, 0.84f, 0.92f, 1f);

            _buttonStyle = new GUIStyle(GUI.skin.button);
            _buttonStyle.normal.textColor = Color.white;

            _activeButtonStyle = new GUIStyle(GUI.skin.button);
            _activeButtonStyle.fontStyle = FontStyle.Bold;
            _activeButtonStyle.normal.textColor = new Color(1f, 0.72f, 0.85f, 1f);

            _toggleButtonStyle = new GUIStyle(GUI.skin.toggle);
            _toggleButtonStyle.normal.textColor = new Color(0.90f, 0.88f, 0.95f, 1f);
        }
    }
}
