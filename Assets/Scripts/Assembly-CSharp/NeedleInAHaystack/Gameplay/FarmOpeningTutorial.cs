using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Video;

namespace NeedleInAHaystack.Gameplay
{
    public sealed partial class HaystackDirector
    {
        private enum FarmOpeningState { Ready, Playing, Dismissed }
        private FarmOpeningState farmOpeningState;
        private static readonly string[] FarmOpeningClips = { "clear-hay.mp4", "open-chest.mp4" };
        private int farmOpeningPage;
        private VideoPlayer farmOpeningVideo;
        private PhysicsPlayerController farmOpeningPlayer;
        private Rect farmOpeningButton;
        private bool farmOpeningButtonPressed;
        private static readonly Color FarmOpeningInk = new Color32(34, 55, 38, 255);
        private static readonly Color FarmOpeningPaper = new Color32(255, 243, 209, 255);
        private static readonly Color FarmOpeningSky = new Color32(57, 99, 78, 255);

        internal int FarmGoalNeedleCount => IsBonusSearchLevel || ObjectiveIsHay ? 0
            : FarmNeedleChestMode ? FarmNeedleChestCount : 1;
        internal int FarmFoundNeedleCount => FarmGoalNeedleCount == 0 ? 0
            : FarmNeedleChestMode ? farmChestNeedlesFound
            : IsVictory || (NeedleLogicalIndex >= 0 && IsNeedleStoredByAnyPlayerServer(NeedleLogicalIndex)) ? 1 : 0;
        internal bool IsFarmOpeningPlaying => farmOpeningState == FarmOpeningState.Playing;

        private void ResetFarmOpening()
        {
            CloseFarmOpening();
            farmOpeningState = FarmOpeningState.Ready;
        }

        private void CloseFarmOpening()
        {
            if (farmOpeningPlayer && farmOpeningState == FarmOpeningState.Playing)
                farmOpeningPlayer.SetMenuInputMode(false);
            farmOpeningPlayer = null;
            farmOpeningButtonPressed = false;
            if (farmOpeningVideo)
            {
                GameplayBackgroundMusic.StopVideo(farmOpeningVideo);
                Destroy(farmOpeningVideo.gameObject);
                farmOpeningVideo = null;
            }
        }

        private bool TickFarmOpening(PhysicsPlayerController player)
        {
            // The automated farm cases exercise gameplay directly. The explicit
            // preview switch allows those same runs to inspect the opening card.
            if (RecoveryIsolation.FarmAutomationPreview) return false;
            if (RecoveryIsolation.ReviewRun &&
                System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-farm-opening-preview") < 0)
                return false;
            if (FarmGoalNeedleCount == 0 || IsVictory || !player || farmOpeningState == FarmOpeningState.Dismissed)
                return false;

            if (farmOpeningState == FarmOpeningState.Ready)
            {
                if (ProductionCanvasHud.CoveringFarm || !player.AcceptGameplayInput ||
                    Cursor.lockState != CursorLockMode.Locked) return false;
                farmOpeningPlayer = player;
                farmOpeningPage = 0;
                farmOpeningState = FarmOpeningState.Playing;
                player.SetMenuInputMode(true);
                return true;
            }

            var mouse = Mouse.current;
            if (mouse == null)
                return true;

            bool pointerOverButton = farmOpeningButton.Contains(OpeningPointerPosition(mouse));
            if (mouse.leftButton.wasPressedThisFrame)
                farmOpeningButtonPressed = pointerOverButton;
            if (mouse.leftButton.wasReleasedThisFrame)
            {
                bool clicked = farmOpeningButtonPressed && pointerOverButton;
                farmOpeningButtonPressed = false;
                if (!clicked)
                    return true;

                farmOpeningButton = default;
                if (++farmOpeningPage <= FarmOpeningClips.Length)
                    PlayFarmOpeningPage();
                else
                {
                    CloseFarmOpening();
                    farmOpeningState = FarmOpeningState.Dismissed;
                }
            }
            return true;
        }

        private static Vector2 OpeningPointerPosition(Mouse mouse)
        {
            Vector2 position = mouse.position.ReadValue();
            return new Vector2(position.x, Screen.height - position.y);
        }

        private static void OpeningRect(Rect r, Color color, float radius = 0)
        {
            GUI.DrawTexture(r, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, color,
                Vector4.zero, Vector4.one * radius);
        }

        private static void OpeningText(Rect rect, string value, int size, Color color, bool bold = false)
        {
            var style = new GUIStyle(GUI.skin.label) {
                font = RailFont(GameLocalization.CurrentCode),
                alignment = TextAnchor.MiddleCenter, fontSize = size, wordWrap = true,
                fontStyle = bold ? FontStyle.Bold : FontStyle.Normal
            };
            style.normal.textColor = color;
            while (style.fontSize > 1 && style.CalcHeight(new GUIContent(value), rect.width) > rect.height)
                style.fontSize--;
            GUI.Label(rect, value, style);
        }

        private void PlayFarmOpeningPage()
        {
            if (!farmOpeningVideo)
            {
                var videoObject = new GameObject("Farm opening footage");
                videoObject.transform.SetParent(transform, false);
                farmOpeningVideo = videoObject.AddComponent<VideoPlayer>();
                farmOpeningVideo.playOnAwake = false;
                farmOpeningVideo.renderMode = VideoRenderMode.APIOnly;
                farmOpeningVideo.audioOutputMode = VideoAudioOutputMode.None;
                farmOpeningVideo.isLooping = true;
            }
            GameplayBackgroundMusic.StopVideo(farmOpeningVideo);
            farmOpeningVideo.url = System.IO.Path.Combine(Application.streamingAssetsPath,
                "FarmOpening", FarmOpeningClips[farmOpeningPage - 1]);
            GameplayBackgroundMusic.PlayVideo(farmOpeningVideo);
        }
        internal float DrawFarmNeedleProgress(Rect hayPanel, Rect safe)
        {
            if (!ClearingFarm || IsVictory || FarmGoalNeedleCount == 0)
                return hayPanel.yMax;

            const float sizeMultiplier = 2f;
            float scale = Mathf.Min(Mathf.Clamp(safe.height / 1080f, .55f, 1.7f) * sizeMultiplier,
                (safe.width - 16f) / 126f);
            if (scale <= 0f) return hayPanel.yMax;

            string language = GameLocalization.CurrentCode;
            string label = GameLocalization.Text("Needles") + " ";
            var content = new GUIContent(GameLocalizationSupplement.ForDisplay(label + FarmFoundNeedleCount + " / " + FarmGoalNeedleCount, language));
            var style = new GUIStyle(GUI.skin.label) {
                font = RailFont(language), alignment = TextAnchor.MiddleCenter, wordWrap = false,
                fontStyle = FontStyle.Bold, fontSize = Mathf.Max(1, Mathf.RoundToInt(17f * scale))
            };
            style.normal.textColor = FarmOpeningInk;
            float maxWidth = safe.width - 16f;
            float padding = 12f * scale;
            Vector2 measured = style.CalcSize(content);
            while (measured.x + padding > maxWidth && style.fontSize > 1)
            {
                style.fontSize--;
                measured = style.CalcSize(content);
            }
            float width = Mathf.Clamp(Mathf.Ceil(measured.x + padding), 126f * scale, maxWidth);
            float left = Mathf.Clamp(hayPanel.center.x - width * .5f, safe.xMin + 8f, safe.xMax - 8f - width);
            var badge = new Rect(left, hayPanel.yMax, width, Mathf.Max(29f * scale, measured.y));
            OpeningRect(badge, FarmOpeningPaper, 7f * scale);
            GUI.Label(badge, content, style);
            return badge.yMax;
        }

        private bool DrawFarmOpening()
        {
            if (farmOpeningState != FarmOpeningState.Playing) return false;
            var mouse = Mouse.current;
            if (Event.current.type != EventType.Repaint) return true;

            string language = GameLocalization.CurrentCode;
            string OpeningPrompt(string source) => GameLocalizationSupplement.ForDisplay(GameLocalization.Text(source), language);
            bool automatic = LocalGameSettings.AutoHayClearing;
            string mode = OpeningPrompt(automatic ? "Automatic clearing" : "Manual clearing");
            string clearHay = automatic && language == "en"
                ? "Walk up to the hay and face it. No click needed."
                : OpeningPrompt(automatic ? "Move close and face the hay to clear it automatically" : "Click or hold the left mouse button to clear hay");
            bool controlsPage = farmOpeningPage == 0;
            bool finalPage = farmOpeningPage == FarmOpeningClips.Length;
            float scale = Mathf.Min(Screen.width / 870f, Screen.height / 730f);
            float width = 780f * scale, height = 670f * scale;
            var card = new Rect((Screen.width - width) / 2f, (Screen.height - height) / 2f, width, height);
            Rect Region(float x, float y, float w, float h) => new Rect(card.x + x*scale, card.y + y*scale, w*scale, h*scale);
            OpeningRect(new Rect(0, 0, Screen.width, Screen.height), new Color(.07f, .13f, .11f, .82f));
            OpeningRect(card, FarmOpeningPaper, 16 * scale);
            string title = controlsPage ? (OpeningPrompt("Move and look"))
                : finalPage ? (OpeningPrompt("Pick up the needle"))
                : (OpeningPrompt("Find the buried chest"));
            OpeningText(Region(20, 14, 740, 57), title, (int)(41 * scale), FarmOpeningInk, true);
            OpeningText(Region(20, 67, 740, 44), GameLocalizationSupplement.ForDisplay(
                    GameLocalization.Format("Needles in this pile: {0} / {1}", FarmFoundNeedleCount, FarmGoalNeedleCount), language), (int)(29 * scale), FarmOpeningInk, true);
            Rect footage = Region(42, 119, 696, 390);
            OpeningRect(footage, FarmOpeningInk);
            if (controlsPage)
            {
                void Keycap(string key, float x, float y)
                {
                    Rect keyRect = Region(x, y, 62, 62);
                    OpeningRect(keyRect, FarmOpeningPaper, 9 * scale);
                    OpeningText(keyRect, key, (int)(32 * scale), FarmOpeningInk, true);
                }
                Keycap("W", 183, 195);
                Keycap("A", 112, 266);
                Keycap("S", 183, 266);
                Keycap("D", 254, 266);
                OpeningText(Region(72, 355, 284, 66), OpeningPrompt("Press WASD to move"),
                    (int)(25 * scale), FarmOpeningPaper, true);

                OpeningRect(Region(524, 195, 83, 133), FarmOpeningPaper, 36 * scale);
                OpeningRect(Region(560, 214, 11, 30), FarmOpeningInk, 5 * scale);
                OpeningText(Region(424, 228, 85, 56), "←", (int)(38 * scale), FarmOpeningPaper, true);
                OpeningText(Region(622, 228, 85, 56), "→", (int)(38 * scale), FarmOpeningPaper, true);
                OpeningText(Region(38, 512, 704, 32), mode, (int)(25 * scale), FarmOpeningInk, true);
                OpeningText(Region(38, 544, 704, 51), clearHay, (int)(21 * scale), FarmOpeningInk, true);
                OpeningText(Region(385, 355, 350, 66), OpeningPrompt("Move the mouse to look around"),
                    (int)(22 * scale), FarmOpeningPaper, true);
            }
            else if (farmOpeningVideo && farmOpeningVideo.isPrepared && farmOpeningVideo.texture)
                GUI.DrawTexture(footage, farmOpeningVideo.texture, ScaleMode.ScaleToFit);
            string caption = finalPage
                ? (FarmNeedleChestMode
                    ? (OpeningPrompt("Press E to open the chest and collect a needle"))
                    : (OpeningPrompt("Press E to open the chest, then E to pick up the needle")))
                : mode + "\n" + clearHay + "\n" + OpeningPrompt("Uncover the buried chest");
            if (!controlsPage)
                OpeningText(Region(38, 512, 704, finalPage ? 52 : 82), caption, (int)((finalPage ? 25 : 22) * scale), FarmOpeningInk, true);
            if (finalPage)
                OpeningText(Region(34, 552, 712, 42), OpeningPrompt("Other chests may contain a pig, bombs, or a hay bale"), (int)(18 * scale), FarmOpeningInk);
            farmOpeningButton = Region(210, 599, 360, 55);
            bool hovered = mouse != null && farmOpeningButton.Contains(OpeningPointerPosition(mouse));
            OpeningRect(farmOpeningButton, hovered ? new Color32(62, 114, 78, 255) : FarmOpeningSky, 8 * scale);
            OpeningText(farmOpeningButton, finalPage ? (OpeningPrompt("Start searching")) : (OpeningPrompt("Next")), (int)(23 * scale), Color.white, true);
            return true;
        }
    }
}
