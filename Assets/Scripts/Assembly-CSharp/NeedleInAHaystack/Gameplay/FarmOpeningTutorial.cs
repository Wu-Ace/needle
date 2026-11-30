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
                farmOpeningVideo.Stop();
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
                alignment = TextAnchor.MiddleCenter, fontSize = size, wordWrap = true,
                fontStyle = bold ? FontStyle.Bold : FontStyle.Normal
            };
            style.normal.textColor = color;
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
            farmOpeningVideo.Stop();
            farmOpeningVideo.url = System.IO.Path.Combine(Application.streamingAssetsPath,
                "FarmOpening", FarmOpeningClips[farmOpeningPage - 1]);
            farmOpeningVideo.Play();
        }
        internal float DrawFarmNeedleProgress(Rect hayPanel, Rect safe)
        {
            if (!ClearingFarm || IsVictory || FarmGoalNeedleCount == 0)
                return hayPanel.yMax;

            const float sizeMultiplier = 2f;
            float scale = Mathf.Min(Mathf.Clamp(safe.height / 1080f, .55f, 1.7f) * sizeMultiplier,
                (safe.width - 16f) / 126f);
            if (scale <= 0f) return hayPanel.yMax;

            string label = GameLocalization.CurrentCode.StartsWith("zh") ? "针 " : "Needles ";
            var content = new GUIContent(label + FarmFoundNeedleCount + " / " + FarmGoalNeedleCount);
            var style = new GUIStyle(GUI.skin.label) {
                alignment = TextAnchor.MiddleCenter, wordWrap = false,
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

            bool zh = GameLocalization.CurrentCode.StartsWith("zh");
            bool controlsPage = farmOpeningPage == 0;
            bool finalPage = farmOpeningPage == FarmOpeningClips.Length;
            float scale = Mathf.Min(Screen.width / 870f, Screen.height / 730f);
            float width = 780f * scale, height = 670f * scale;
            var card = new Rect((Screen.width - width) / 2f, (Screen.height - height) / 2f, width, height);
            Rect Region(float x, float y, float w, float h) => new Rect(card.x + x*scale, card.y + y*scale, w*scale, h*scale);
            OpeningRect(new Rect(0, 0, Screen.width, Screen.height), new Color(.07f, .13f, .11f, .82f));
            OpeningRect(card, FarmOpeningPaper, 16 * scale);
            string title = controlsPage ? (zh ? "移动与视角" : "Move and look")
                : finalPage ? (zh ? "开箱取针" : "Pick up the needle")
                : (zh ? "清草找宝箱" : "Find the buried chest");
            OpeningText(Region(20, 14, 740, 57), title, (int)(41 * scale), FarmOpeningInk, true);
            OpeningText(Region(20, 67, 740, 44), (zh ? "本草堆已找到 " : "Needles in this pile  ") +
                FarmFoundNeedleCount + " / " + FarmGoalNeedleCount, (int)(29 * scale), FarmOpeningInk, true);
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
                OpeningText(Region(72, 355, 284, 66), zh ? "按 WASD 移动" : "Press WASD to move",
                    (int)(25 * scale), FarmOpeningPaper, true);

                OpeningRect(Region(524, 195, 83, 133), FarmOpeningPaper, 36 * scale);
                OpeningRect(Region(560, 214, 11, 30), FarmOpeningInk, 5 * scale);
                OpeningText(Region(424, 228, 85, 56), "←", (int)(38 * scale), FarmOpeningPaper, true);
                OpeningText(Region(622, 228, 85, 56), "→", (int)(38 * scale), FarmOpeningPaper, true);
                OpeningText(Region(409, 355, 312, 66), zh ? "移动鼠标转动镜头" : "Move the mouse to look around",
                    (int)(25 * scale), FarmOpeningPaper, true);
            }
            else if (farmOpeningVideo && farmOpeningVideo.isPrepared && farmOpeningVideo.texture)
                GUI.DrawTexture(footage, farmOpeningVideo.texture, ScaleMode.ScaleToFit);
            string caption = finalPage
                ? (FarmNeedleChestMode
                    ? (zh ? "靠近按 E 开箱，即可获得一根针" : "Press E to open the chest and collect a needle")
                    : (zh ? "靠近按 E 开箱，再按 E 拾取针" : "Press E to open the chest, then E to pick up the needle"))
                : (zh ? "左键清草，露出草堆里埋着的宝箱" : "Left-click to clear hay and uncover the chest");
            if (!controlsPage)
                OpeningText(Region(38, 512, 704, 52), caption, (int)(25 * scale), FarmOpeningInk, true);
            if (finalPage)
                OpeningText(Region(34, 552, 712, 42), zh ? "其他宝箱也可能开出小猪、炸弹或草捆"
                    : "Other chests may contain a pig, bombs, or a hay bale", (int)(18 * scale), FarmOpeningInk);
            farmOpeningButton = Region(210, 599, 360, 55);
            bool hovered = mouse != null && farmOpeningButton.Contains(OpeningPointerPosition(mouse));
            OpeningRect(farmOpeningButton, hovered ? new Color32(62, 114, 78, 255) : FarmOpeningSky, 8 * scale);
            OpeningText(farmOpeningButton, finalPage ? (zh ? "开始找针" : "Start searching") : (zh ? "下一页" : "Next"), (int)(23 * scale), Color.white, true);
            return true;
        }
    }
}
