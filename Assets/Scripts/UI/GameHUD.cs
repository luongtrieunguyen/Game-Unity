using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace NeonSurvivor
{
    /// <summary>
    /// Builds and drives the prototype uGUI HUD, animated HP/XP bars, 3-card level-up selector, and end screen.
    /// </summary>
    public class GameHUD : MonoBehaviour
    {
        private Font _font;
        private Sprite _solidSprite;

        // Top HUD
        private Image _hpFill;
        private Text _hpText;
        private Image _dashFill;
        private Text _timerText;
        private Image _xpFill;
        private Text _levelText;
        private Text _killsText;

        private Coroutine _hpTween;
        private Coroutine _xpTween;
        private float _hpTargetFill = 1f;
        private float _xpTargetFill = 0f;

        // Level-up modal
        private GameObject _levelUpOverlay;
        private RectTransform _levelUpPanel;
        private readonly List<Button> _upgradeButtons = new List<Button>();
        private readonly List<Text> _upgradeTitles = new List<Text>();
        private readonly List<Text> _upgradeDescs = new List<Text>();
        private readonly List<Image> _upgradeAccents = new List<Image>();
        private List<UpgradeOption> _currentChoices;

        // End screen
        private GameObject _endOverlay;
        private RectTransform _endPanel;
        private Text _endTitle;
        private Text _endSummary;

        private PlayerController _player;

        public void Initialize(PlayerController player)
        {
            _player = player;
            _solidSprite = VectorSprites.SolidSquare();
            _font = Font.CreateDynamicFontFromOSFont(new[] { "Segoe UI", "Arial", "Liberation Sans" }, 28);
            if (_font == null)
                _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            BuildCanvas();
            BindEvents();
            RefreshAll();
        }

        private void OnDestroy()
        {
            if (GameLoop.Instance != null)
            {
                GameLoop.Instance.StateChanged -= OnStateChanged;
                GameLoop.Instance.StatsChanged -= RefreshAll;
                GameLoop.Instance.LevelReached -= OnLevelReached;
                GameLoop.Instance.UpgradeChoiceOpened -= OnUpgradeChoiceOpened;
            }

            if (_player != null)
                _player.HealthChanged -= OnHealthChanged;
        }

        private void BindEvents()
        {
            if (GameLoop.Instance != null)
            {
                GameLoop.Instance.StateChanged += OnStateChanged;
                GameLoop.Instance.StatsChanged += RefreshAll;
                GameLoop.Instance.LevelReached += OnLevelReached;
                GameLoop.Instance.UpgradeChoiceOpened += OnUpgradeChoiceOpened;
            }

            if (_player != null)
                _player.HealthChanged += OnHealthChanged;
        }

        private void Update()
        {
            if (_player != null && _dashFill != null)
            {
                _dashFill.fillAmount = _player.DashCooldownRatio;
            }

            var kb = Keyboard.current;
            if (kb == null || GameLoop.Instance == null)
                return;

            if (GameLoop.Instance.State == RunState.LevelUp && _currentChoices != null)
            {
                if (kb.digit1Key.wasPressedThisFrame && _currentChoices.Count >= 1) PickUpgrade(0);
                else if (kb.digit2Key.wasPressedThisFrame && _currentChoices.Count >= 2) PickUpgrade(1);
                else if (kb.digit3Key.wasPressedThisFrame && _currentChoices.Count >= 3) PickUpgrade(2);
            }
            else if (GameLoop.Instance.State == RunState.Won || GameLoop.Instance.State == RunState.Lost)
            {
                if (kb.rKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame)
                {
                    SynthAudio.Instance?.PlayUiClick();
                    GameLoop.Instance.Restart();
                }
            }
        }

        private void BuildCanvas()
        {
            var canvasGo = new GameObject("HUDCanvas");
            canvasGo.transform.SetParent(transform, false);

            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 100;

            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            canvasGo.AddComponent<GraphicRaycaster>();

            BuildTopBar(canvasGo.transform);
            BuildControlHint(canvasGo.transform);
            BuildLevelUpOverlay(canvasGo.transform);
            BuildEndOverlay(canvasGo.transform);
        }

        private void BuildTopBar(Transform root)
        {
            // Left: HP + Dash
            var hpPanel = CreatePanel("HpPanel", root, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(36f, -30f), new Vector2(340f, 84f), Palette.PanelBg);
            _hpText = CreateText("HpLabel", hpPanel, new Vector2(18f, -12f), new Vector2(304f, 28f), "HP 5 / 5", 20, TextAnchor.MiddleLeft, Palette.TextPrimary, FontStyle.Bold);
            _hpFill = CreateFilledBar("HpBar", hpPanel, new Vector2(18f, -42f), new Vector2(304f, 14f), Palette.EnemyChaser, Palette.Abyss);
            _dashFill = CreateFilledBar("DashBar", hpPanel, new Vector2(18f, -64f), new Vector2(180f, 6f), Palette.PlayerSecondary, Palette.Abyss);
            CreateText("DashLabel", hpPanel, new Vector2(208f, -72f), new Vector2(114f, 20f), "DASH", 12, TextAnchor.MiddleRight, Palette.TextMuted, FontStyle.Bold);

            // Center: Survival Goal Timer
            var timerPanel = CreatePanel("TimerPanel", root, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -26f), new Vector2(220f, 86f), Palette.PanelBg);
            CreateText("GoalLabel", timerPanel, new Vector2(0f, -10f), new Vector2(220f, 22f), "SURVIVE", 14, TextAnchor.MiddleCenter, Palette.TextMuted, FontStyle.Bold, centered: true);
            _timerText = CreateText("TimerValue", timerPanel, new Vector2(0f, -32f), new Vector2(220f, 44f), "01:00", 36, TextAnchor.MiddleCenter, Palette.TextPrimary, FontStyle.Bold, centered: true);

            // Right: Level + XP + Kills
            var xpPanel = CreatePanel("XpPanel", root, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-36f, -30f), new Vector2(340f, 84f), Palette.PanelBg);
            _levelText = CreateText("LevelLabel", xpPanel, new Vector2(18f, -12f), new Vector2(150f, 28f), "LVL 1", 20, TextAnchor.MiddleLeft, Palette.ExpGem, FontStyle.Bold);
            _killsText = CreateText("KillsLabel", xpPanel, new Vector2(172f, -12f), new Vector2(150f, 28f), "KILLS 0", 18, TextAnchor.MiddleRight, Palette.TextMuted, FontStyle.Bold);
            _xpFill = CreateFilledBar("XpBar", xpPanel, new Vector2(18f, -44f), new Vector2(304f, 16f), Palette.ExpGem, Palette.Abyss);
        }

        private void BuildControlHint(Transform root)
        {
            var hintBg = CreatePanel("HintPanel", root, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(36f, 28f), new Vector2(470f, 40f), Palette.PanelBg);
            CreateText("HintText", hintBg, new Vector2(16f, -6f), new Vector2(440f, 28f), "WASD / Arrows: Move   •   Space: Dash   •   Auto-Fire", 15, TextAnchor.MiddleLeft, Palette.TextMuted, FontStyle.Normal);
        }

        private void BuildLevelUpOverlay(Transform root)
        {
            _levelUpOverlay = CreateFullOverlay("LevelUpOverlay", root, new Color(0.02f, 0.03f, 0.06f, 0.72f));
            _levelUpPanel = CreatePanel("LevelUpPanel", _levelUpOverlay.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(920f, 400f), Palette.PanelBg);

            CreateText("LevelUpTitle", _levelUpPanel, new Vector2(0f, -26f), new Vector2(920f, 48f), "SYSTEM UPGRADE", 34, TextAnchor.MiddleCenter, Palette.AccentGold, FontStyle.Bold, centered: true);
            CreateText("LevelUpSub", _levelUpPanel, new Vector2(0f, -74f), new Vector2(920f, 28f), "Choose 1 module (Click or Press 1 / 2 / 3)", 17, TextAnchor.MiddleCenter, Palette.TextMuted, FontStyle.Normal, centered: true);

            for (int i = 0; i < 3; i++)
            {
                int idx = i;
                float x = (i - 1) * 286f;
                var cardRect = CreatePanel($"Card_{i + 1}", _levelUpPanel, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(x, -44f), new Vector2(262f, 230f), Palette.CardBg);

                var accentBar = CreatePanel("AccentBar", cardRect, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(262f, 8f), Palette.PlayerPrimary).GetComponent<Image>();
                var hotkey = CreateText("Hotkey", cardRect, new Vector2(16f, -22f), new Vector2(60f, 26f), $"[{i + 1}]", 16, TextAnchor.MiddleLeft, Palette.TextMuted, FontStyle.Bold);
                var title = CreateText("Title", cardRect, new Vector2(18f, -64f), new Vector2(226f, 44f), "Upgrade", 24, TextAnchor.UpperLeft, Palette.TextPrimary, FontStyle.Bold);
                var desc = CreateText("Desc", cardRect, new Vector2(18f, -118f), new Vector2(226f, 88f), "Description", 18, TextAnchor.UpperLeft, Palette.TextMuted, FontStyle.Normal);
                hotkey.raycastTarget = false;
                title.raycastTarget = false;
                desc.raycastTarget = false;

                var btn = cardRect.gameObject.AddComponent<Button>();
                btn.targetGraphic = cardRect.GetComponent<Image>();
                accentBar.raycastTarget = false;
                var colors = btn.colors;
                colors.normalColor = Palette.CardBg;
                colors.highlightedColor = Palette.CardHover;
                colors.pressedColor = Palette.PlayerPrimary;
                btn.colors = colors;
                btn.onClick.AddListener(() => PickUpgrade(idx));

                _upgradeButtons.Add(btn);
                _upgradeTitles.Add(title);
                _upgradeDescs.Add(desc);
                _upgradeAccents.Add(accentBar);
            }

            _levelUpOverlay.SetActive(false);
        }

        private void BuildEndOverlay(Transform root)
        {
            _endOverlay = CreateFullOverlay("EndOverlay", root, new Color(0.02f, 0.03f, 0.06f, 0.78f));
            _endPanel = CreatePanel("EndPanel", _endOverlay.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(540f, 340f), Palette.PanelBg);

            _endTitle = CreateText("EndTitle", _endPanel, new Vector2(0f, -34f), new Vector2(540f, 60f), "VICTORY", 42, TextAnchor.MiddleCenter, Palette.AccentGold, FontStyle.Bold, centered: true);
            _endSummary = CreateText("EndSummary", _endPanel, new Vector2(0f, -110f), new Vector2(460f, 110f), "", 21, TextAnchor.MiddleCenter, Palette.TextPrimary, FontStyle.Normal, centered: true);

            var restartRect = CreatePanel("RestartButton", _endPanel, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 36f), new Vector2(260f, 58f), Palette.PlayerPrimary);
            var restartText = CreateText("RestartText", restartRect, Vector2.zero, new Vector2(260f, 58f), "PLAY AGAIN (R)", 22, TextAnchor.MiddleCenter, Palette.Abyss, FontStyle.Bold, centered: true);
            restartText.raycastTarget = false;

            var btn = restartRect.gameObject.AddComponent<Button>();
            btn.targetGraphic = restartRect.GetComponent<Image>();
            btn.onClick.AddListener(() =>
            {
                SynthAudio.Instance?.PlayUiClick();
                GameLoop.Instance?.Restart();
            });

            _endOverlay.SetActive(false);
        }

        private void OnHealthChanged(int current, int max)
        {
            if (_hpText != null)
                _hpText.text = $"HP {current} / {max}";

            float target = max > 0 ? (float)current / max : 0f;
            if (!Mathf.Approximately(target, _hpTargetFill))
            {
                _hpTargetFill = target;
                if (_hpTween != null) StopCoroutine(_hpTween);
                _hpTween = StartCoroutine(TweenFill(_hpFill, target, 0.25f));
            }
        }

        private void OnLevelReached(int level)
        {
            SynthAudio.Instance?.PlayLevelUp();
            FeedbackManager.Instance?.PlayMilestoneMoment(Palette.AccentGold);
        }

        private void OnUpgradeChoiceOpened(List<UpgradeOption> choices)
        {
            _currentChoices = choices;
            if (_levelUpOverlay == null) return;

            for (int i = 0; i < _upgradeButtons.Count; i++)
            {
                bool has = i < choices.Count;
                _upgradeButtons[i].gameObject.SetActive(has);
                if (has)
                {
                    _upgradeTitles[i].text = choices[i].Title;
                    _upgradeDescs[i].text = choices[i].Description;
                    _upgradeAccents[i].color = choices[i].Accent;
                }
            }

            _levelUpOverlay.SetActive(true);
            StartCoroutine(Ease.Tween(0.26f, t =>
            {
                if (_levelUpPanel != null)
                    _levelUpPanel.localScale = Vector3.one * Mathf.Lerp(0.85f, 1f, t);
            }, Ease.OutBack, unscaled: true));
        }

        private void PickUpgrade(int index)
        {
            if (_currentChoices == null || index < 0 || index >= _currentChoices.Count)
                return;

            SynthAudio.Instance?.PlayUiClick();
            _levelUpOverlay.SetActive(false);
            var choice = _currentChoices[index];
            _currentChoices = null;
            GameLoop.Instance?.SelectUpgrade(choice);
        }

        private void OnStateChanged(RunState state)
        {
            if (state == RunState.Won || state == RunState.Lost)
            {
                _levelUpOverlay?.SetActive(false);
                if (_endOverlay != null && GameLoop.Instance != null)
                {
                    bool won = state == RunState.Won;
                    _endTitle.text = won ? "SECTOR CLEARED" : "SIGNAL LOST";
                    _endTitle.color = won ? Palette.AccentGold : Palette.EnemyChaser;
                    _endSummary.text =
                        $"Survived: {FormatTime(GameLoop.Instance.ElapsedSeconds)} / {FormatTime(GameLoop.Instance.SurviveTargetSeconds)}\n" +
                        $"Level Reached: {GameLoop.Instance.Level}   •   Enemies Defeated: {GameLoop.Instance.Kills}";
                    _endOverlay.SetActive(true);
                    StartCoroutine(Ease.Tween(0.28f, t =>
                    {
                        if (_endPanel != null)
                            _endPanel.localScale = Vector3.one * Mathf.Lerp(0.86f, 1f, t);
                    }, Ease.OutBack, unscaled: true));
                }
            }
        }

        private void RefreshAll()
        {
            if (GameLoop.Instance == null) return;

            if (_timerText != null)
            {
                _timerText.text = FormatTime(GameLoop.Instance.RemainingSeconds);
                _timerText.color = GameLoop.Instance.RemainingSeconds <= 10f ? Palette.AccentGold : Palette.TextPrimary;
            }

            if (_levelText != null)
                _levelText.text = $"LVL {GameLoop.Instance.Level}";

            if (_killsText != null)
                _killsText.text = $"KILLS {GameLoop.Instance.Kills}";

            if (_player != null && _hpText != null)
            {
                _hpText.text = $"HP {_player.CurrentHp} / {_player.MaxHp}";
                float hpRatio = _player.MaxHp > 0 ? (float)_player.CurrentHp / _player.MaxHp : 0f;
                if (!Mathf.Approximately(hpRatio, _hpTargetFill))
                {
                    _hpTargetFill = hpRatio;
                    if (_hpTween != null) StopCoroutine(_hpTween);
                    _hpTween = StartCoroutine(TweenFill(_hpFill, hpRatio, 0.25f));
                }
            }

            float xpRatio = GameLoop.Instance.XpToNextLevel > 0
                ? (float)GameLoop.Instance.CurrentXp / GameLoop.Instance.XpToNextLevel
                : 0f;

            if (!Mathf.Approximately(xpRatio, _xpTargetFill))
            {
                _xpTargetFill = xpRatio;
                if (_xpTween != null) StopCoroutine(_xpTween);
                _xpTween = StartCoroutine(TweenFill(_xpFill, xpRatio, 0.25f));
            }
        }

        private IEnumerator TweenFill(Image img, float target, float duration)
        {
            if (img == null) yield break;
            float start = img.fillAmount;
            yield return Ease.Tween(duration, t =>
            {
                if (img != null) img.fillAmount = Mathf.Lerp(start, target, t);
            }, Ease.OutCubic, unscaled: true);
        }

        private static string FormatTime(float seconds)
        {
            int total = Mathf.CeilToInt(seconds);
            int mins = total / 60;
            int secs = total % 60;
            return $"{mins:00}:{secs:00}";
        }

        private RectTransform CreatePanel(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 anchoredPos, Vector2 size, Color color)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rect = go.AddComponent<RectTransform>();
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.pivot = pivot;
            rect.anchoredPosition = anchoredPos;
            rect.sizeDelta = size;

            var img = go.AddComponent<Image>();
            img.sprite = _solidSprite;
            img.color = color;
            return rect;
        }

        private Image CreateFilledBar(string name, Transform parent, Vector2 pos, Vector2 size, Color fillColor, Color bgColor)
        {
            var bg = CreatePanel($"{name}_Bg", parent, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), pos, size, bgColor);

            var fillGo = new GameObject(name);
            fillGo.transform.SetParent(bg, false);
            var rect = fillGo.AddComponent<RectTransform>();
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;

            var img = fillGo.AddComponent<Image>();
            img.sprite = _solidSprite;
            img.type = Image.Type.Filled;
            img.fillMethod = Image.FillMethod.Horizontal;
            img.fillAmount = 1f;
            img.color = fillColor;
            return img;
        }

        private Text CreateText(string name, Transform parent, Vector2 pos, Vector2 size, string content, int fontSize, TextAnchor alignment, Color color, FontStyle style, bool centered = false)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rect = go.AddComponent<RectTransform>();
            if (centered)
            {
                rect.anchorMin = new Vector2(0.5f, 1f);
                rect.anchorMax = new Vector2(0.5f, 1f);
                rect.pivot = new Vector2(0.5f, 1f);
            }
            else
            {
                rect.anchorMin = new Vector2(0f, 1f);
                rect.anchorMax = new Vector2(0f, 1f);
                rect.pivot = new Vector2(0f, 1f);
            }
            rect.anchoredPosition = pos;
            rect.sizeDelta = size;

            var txt = go.AddComponent<Text>();
            txt.font = _font;
            txt.fontSize = fontSize;
            txt.fontStyle = style;
            txt.alignment = alignment;
            txt.color = color;
            txt.text = content;
            txt.horizontalOverflow = HorizontalWrapMode.Wrap;
            txt.verticalOverflow = VerticalWrapMode.Overflow;
            return txt;
        }

        private GameObject CreateFullOverlay(string name, Transform parent, Color color)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rect = go.AddComponent<RectTransform>();
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;

            var img = go.AddComponent<Image>();
            img.sprite = _solidSprite;
            img.color = color;
            return go;
        }
    }
}
