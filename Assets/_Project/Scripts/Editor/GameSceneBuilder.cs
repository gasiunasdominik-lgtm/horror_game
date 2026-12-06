using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;
using Vchod.Core;
using Vchod.Player;
using Vchod.Systems;
using Vchod.World;
using Vchod.Audio;
using Vchod.Enemy;
using Unity.AI.Navigation;
using Vchod.UI;
using static Vchod.EditorTools.SceneBuildUtil;

namespace Vchod.EditorTools
{
    /// <summary>
    /// Builds the Game scene wiring from code so it can be re-run after changes
    /// (menu: Vchod/Rebuild Game Scene Wiring). Idempotent: finds before it creates.
    /// </summary>
    public static class GameSceneBuilder
    {
        public const string ScenePath = "Assets/_Project/Scenes/Game.unity";
        public const string DataFolder = "Assets/_Project/Data";

        [MenuItem("Vchod/Rebuild Game Scene Wiring")]
        public static void BuildAll()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new System.InvalidOperationException("Exit Play Mode before rebuilding the scene wiring");
            var scene = EditorSceneManager.GetActiveScene();
            if (scene.path != ScenePath) scene = EditorSceneManager.OpenScene(ScenePath);

            EnsureFolder(DataFolder);
            var player = SetupPlayer();
            SetupUI(player);
            var systems = FindOrCreateRoot("Systems");
            GetOrAdd<GameBootstrap>(systems);
            var lightTimer = SetupLightTimer(systems);
            var house = SetupHouse(player, lightTimer);
            SetupCo(systems, player, house);
            SetupFirefighter(player, house, lightTimer);
            SetupEnvironment();

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
        }

        private static PlayerController SetupPlayer()
        {
            var config = LoadOrCreateAsset<PlayerConfig>($"{DataFolder}/PlayerConfig.asset");

            var root = FindOrCreateRoot("Player");
            root.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);

            var body = GetOrAdd<CharacterController>(root);
            body.height = 1.75f;
            body.radius = 0.3f;
            body.center = new Vector3(0f, 0.875f, 0f);
            body.stepOffset = 0.3f;
            body.skinWidth = 0.03f;

            var pivot = FindOrCreateChild(root.transform, "CameraPivot");
            pivot.transform.localPosition = new Vector3(0f, 1.6f, 0f);
            pivot.transform.localRotation = Quaternion.identity;

            var cam = GameObject.Find("Main Camera") ?? Camera.main?.gameObject;
            if (cam != null)
            {
                cam.transform.SetParent(pivot.transform, false);
                cam.transform.localPosition = Vector3.zero;
                cam.transform.localRotation = Quaternion.identity;
                var camera = cam.GetComponent<Camera>();
                camera.nearClipPlane = 0.05f;
                camera.farClipPlane = 60f;
                camera.fieldOfView = 70f;
            }

            var controller = GetOrAdd<PlayerController>(root);
            SetRef(controller, "config", config);
            SetRef(controller, "cameraPivot", pivot.transform);

            var interactor = GetOrAdd<PlayerInteractor>(root);
            SetRef(interactor, "controller", controller);
            return controller;
        }

        private static LightTimer SetupLightTimer(GameObject systems)
        {
            var config = LoadOrCreateAsset<LightTimerConfig>($"{DataFolder}/LightTimerConfig.asset");
            var timer = GetOrAdd<LightTimer>(systems);
            SetRef(timer, "config", config);
            return timer;
        }

        private static void SetupCo(GameObject systems, PlayerController player, ModuleLayoutBuilder house)
        {
            var config = LoadOrCreateAsset<CoConfig>($"{DataFolder}/CoConfig.asset");
            var co = GetOrAdd<CoSystem>(systems);
            SetRef(co, "config", config);
            SetRef(co, "player", player);
            SetRef(co, "house", house);

            var endings = GetOrAdd<EndingsManager>(systems);
            SetRef(endings, "player", player);
            SetRef(endings, "co", co);
            SetRef(GetOrAdd<OnboardingHints>(systems), "lightTimer", systems.GetComponent<LightTimer>());

            var cam = player.CameraPivot.GetComponentInChildren<Camera>().gameObject;
            var lowPass = GetOrAdd<AudioLowPassFilter>(cam);
            lowPass.cutoffFrequency = SymptomState.OpenCutoff;
            var hum = GetOrAdd<AudioSource>(cam);
            hum.playOnAwake = false;
            hum.spatialBlend = 0f;
            hum.loop = true;

            var symptoms = GetOrAdd<SymptomEffects>(systems);
            SetRef(symptoms, "co", co);
            SetRef(symptoms, "player", player);
            SetRef(symptoms, "lowPass", lowPass);
            SetRef(symptoms, "hum", hum);
            SetRef(symptoms, "view", cam.GetComponent<Camera>());

            var detectorGo = FindOrCreateRoot("CoDetector");
            GetOrAdd<AudioSource>(detectorGo);
            var detector = GetOrAdd<CoDetectorBeeper>(detectorGo);
            SetRef(detector, "co", co);
            SetRef(detector, "house", house);
        }

        private static void SetupFirefighter(PlayerController player, ModuleLayoutBuilder house, LightTimer lightTimer)
        {
            var config = LoadOrCreateAsset<FirefighterConfig>($"{DataFolder}/FirefighterConfig.asset");
            var prefab = FirefighterAssetBuilder.Build();

            var existing = GameObject.Find("/Firefighter");
            if (existing != null) Object.DestroyImmediate(existing);
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            instance.transform.position = new Vector3(0f, 0f, 20f);

            var controller = instance.GetComponent<FirefighterController>();
            SetRef(controller, "config", config);
            SetRef(controller, "player", player);
            SetRef(controller, "house", house);
            SetRef(controller, "lightTimer", lightTimer);
            SetRef(controller, "eyes", instance.transform.Find("Eyes"));
        }

        private static ModuleLayoutBuilder SetupHouse(PlayerController player, LightTimer lightTimer)
        {
            var houseConfig = GreyboxAssetBuilder.BuildAll();
            var house = FindOrCreateRoot("House");
            house.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            var builder = GetOrAdd<ModuleLayoutBuilder>(house);
            SetRef(builder, "config", houseConfig);
            SetRef(builder, "lightTimer", lightTimer);
            SetRef(builder, "player", player);

            var surface = GetOrAdd<NavMeshSurface>(house);
            surface.collectObjects = CollectObjects.Children;
            surface.useGeometry = UnityEngine.AI.NavMeshCollectGeometry.PhysicsColliders;
            SetRef(builder, "navMeshSurface", surface);

            var noise = GetOrAdd<PlayerNoise>(player.gameObject);
            SetRef(noise, "controller", player);
            var stepsGo = FindOrCreateChild(player.transform, "Footsteps");
            var stepsSrc = GetOrAdd<AudioSource>(stepsGo);
            stepsSrc.playOnAwake = false;
            stepsSrc.spatialBlend = 0f;
            SetRef(noise, "steps", stepsSrc);
            return builder;
        }

        /// <summary>Indoor night: no sun, dark ambient, dark fog that limits view (also a perf budget).</summary>
        private static void SetupEnvironment()
        {
            var sun = GameObject.Find("/Directional Light");
            if (sun != null) sun.SetActive(false);

            RenderSettings.ambientMode = AmbientMode.Flat;
            // IDEA 6. 12.: darker overall; the near-sight light on the camera keeps arm's reach readable.
            RenderSettings.ambientLight = new Color(0.075f, 0.08f, 0.1f);
            RenderSettings.skybox = null;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = new Color(0.015f, 0.016f, 0.02f);
            RenderSettings.fogDensity = 0.1f;

            var cam = Camera.main;
            if (cam != null)
            {
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = Color.black;
                // Eyes used to the dark: a faint, cold, shadowless glow within ~3 m of the player.
                var near = FindOrCreateChild(cam.transform, "NearSight");
                near.transform.localPosition = new Vector3(0f, 0.1f, 0.2f);
                var light = GetOrAdd<Light>(near);
                light.type = LightType.Point;
                light.range = 3.0f;
                light.intensity = 1.3f;
                light.color = new Color(0.62f, 0.68f, 0.8f);
                light.shadows = LightShadows.None;
            }
        }

        private static void SetupUI(PlayerController player)
        {
            var canvas = GameObject.Find("/UI");
            if (canvas == null)
            {
                Debug.LogError("UI canvas missing from Game scene");
                return;
            }

            var crosshairGo = FindOrCreateChild(canvas.transform, "Crosshair");
            var crosshairRect = GetOrAdd<RectTransform>(crosshairGo);
            crosshairRect.anchorMin = crosshairRect.anchorMax = new Vector2(0.5f, 0.5f);
            crosshairRect.sizeDelta = new Vector2(6f, 6f);
            crosshairRect.anchoredPosition = Vector2.zero;
            var image = GetOrAdd<Image>(crosshairGo);
            image.sprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Knob.psd");
            image.color = new Color(1f, 1f, 1f, 0.8f);
            image.raycastTarget = false;
            var group = GetOrAdd<CanvasGroup>(crosshairGo);
            group.interactable = false;
            group.blocksRaycasts = false;

            var promptGo = FindOrCreateChild(canvas.transform, "InteractionPrompt");
            var promptRect = GetOrAdd<RectTransform>(promptGo);
            promptRect.anchorMin = promptRect.anchorMax = new Vector2(0.5f, 0.5f);
            promptRect.sizeDelta = new Vector2(600f, 60f);
            promptRect.anchoredPosition = new Vector2(0f, -70f);
            var text = GetOrAdd<TextMeshProUGUI>(promptGo);
            text.text = string.Empty;
            text.fontSize = 30f;
            text.alignment = TextAlignmentOptions.Center;
            text.color = new Color(0.92f, 0.9f, 0.85f, 0.95f);
            text.raycastTarget = false;
            text.enabled = false;

            var view = GetOrAdd<InteractionPromptView>(canvas);
            SetRef(view, "interactor", player.GetComponent<PlayerInteractor>());
            SetRef(view, "promptText", text);
            SetRef(view, "crosshair", group);

            var subGo = FindOrCreateChild(canvas.transform, "Subtitle");
            var subRect = GetOrAdd<RectTransform>(subGo);
            subRect.anchorMin = subRect.anchorMax = new Vector2(0.5f, 0f);
            subRect.sizeDelta = new Vector2(1400f, 120f);
            subRect.anchoredPosition = new Vector2(0f, 110f);
            var sub = GetOrAdd<TextMeshProUGUI>(subGo);
            sub.text = string.Empty;
            sub.fontSize = 34f;
            sub.alignment = TextAlignmentOptions.Center;
            sub.color = new Color(0.95f, 0.92f, 0.82f, 1f);
            sub.outlineWidth = 0.2f;
            sub.outlineColor = new Color32(0, 0, 0, 220);
            sub.raycastTarget = false;
            sub.enabled = false;
            var subView = GetOrAdd<SubtitleView>(canvas);
            SetRef(subView, "text", sub);

            // Onboarding hints: top centre, smaller and warmer than speech.
            var hintGo = FindOrCreateChild(canvas.transform, "Hint");
            var hintRect = GetOrAdd<RectTransform>(hintGo);
            hintRect.anchorMin = hintRect.anchorMax = new Vector2(0.5f, 1f);
            hintRect.pivot = new Vector2(0.5f, 1f);
            hintRect.sizeDelta = new Vector2(1300f, 90f);
            hintRect.anchoredPosition = new Vector2(0f, -60f);
            var hintText = GetOrAdd<TextMeshProUGUI>(hintGo);
            hintText.text = string.Empty;
            hintText.fontSize = 26f;
            hintText.alignment = TextAlignmentOptions.Center;
            hintText.color = new Color(0.88f, 0.72f, 0.42f, 1f);
            hintText.raycastTarget = false;
            hintText.textWrappingMode = TextWrappingModes.Normal;
            hintText.enabled = false;
            SetRef(GetOrAdd<HintView>(canvas), "text", hintText);

            // Cut to black (fire stairs, shortcut): over the game and subtitles, under the readers and menus.
            var fadeGo = FindOrCreateChild(canvas.transform, "Fade");
            var fadeRect = GetOrAdd<RectTransform>(fadeGo);
            fadeRect.anchorMin = Vector2.zero;
            fadeRect.anchorMax = Vector2.one;
            fadeRect.offsetMin = fadeRect.offsetMax = Vector2.zero;
            var fadeImage = GetOrAdd<Image>(fadeGo);
            fadeImage.color = Color.black;
            fadeImage.raycastTarget = false;
            var fadeGroup = GetOrAdd<CanvasGroup>(fadeGo);
            fadeGroup.alpha = 0f;
            fadeGroup.blocksRaycasts = false;
            fadeGroup.interactable = false;
            SetRef(GetOrAdd<ScreenFadeView>(canvas), "group", fadeGroup);

            // Story piece reader: dim panel over the game, under the ending screen.
            var storyGo = FindOrCreateChild(canvas.transform, "Story");
            var storyRect = GetOrAdd<RectTransform>(storyGo);
            storyRect.anchorMin = Vector2.zero;
            storyRect.anchorMax = Vector2.one;
            storyRect.offsetMin = storyRect.offsetMax = Vector2.zero;
            var dim = GetOrAdd<Image>(storyGo);
            dim.color = new Color(0f, 0f, 0f, 0.82f);
            dim.raycastTarget = false;
            var storyGroup = GetOrAdd<CanvasGroup>(storyGo);
            storyGroup.alpha = 0f;
            storyGroup.blocksRaycasts = false;
            storyGroup.interactable = false;

            TextMeshProUGUI StoryLine(string name, float y, float size, float width, float height, TextAlignmentOptions align)
            {
                var go = FindOrCreateChild(storyGo.transform, name);
                var rect = GetOrAdd<RectTransform>(go);
                rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
                rect.sizeDelta = new Vector2(width, height);
                rect.anchoredPosition = new Vector2(0f, y);
                var t = GetOrAdd<TextMeshProUGUI>(go);
                t.fontSize = size;
                t.alignment = align;
                t.color = new Color(0.92f, 0.9f, 0.85f, 1f);
                t.raycastTarget = false;
                t.textWrappingMode = TextWrappingModes.Normal;
                return t;
            }

            var storyTitle = StoryLine("Title", 250f, 40f, 1000f, 70f, TextAlignmentOptions.Center);
            var storyBody = StoryLine("Body", -10f, 28f, 900f, 420f, TextAlignmentOptions.TopLeft);
            var storyCounter = StoryLine("Counter", -290f, 20f, 1000f, 40f, TextAlignmentOptions.Center);
            storyCounter.color = new Color(0.7f, 0.68f, 0.64f, 1f);
            var storyHint = StoryLine("Hint", -330f, 20f, 1000f, 40f, TextAlignmentOptions.Center);
            storyHint.text = "E  Zavřít";
            storyHint.color = new Color(0.7f, 0.68f, 0.64f, 1f);
            var storyView = GetOrAdd<StoryView>(canvas);
            SetRef(storyView, "group", storyGroup);
            SetRef(storyView, "title", storyTitle);
            SetRef(storyView, "body", storyBody);
            SetRef(storyView, "counter", storyCounter);
            SetRef(storyView, "player", player);

            // Pause (Esc / Start) and the shared settings panel, above the story reader.
            var pauseRoot = FindOrCreateChild(canvas.transform, "Pause");
            UiWidgets.Stretch(pauseRoot);
            var pauseDim = GetOrAdd<Image>(pauseRoot);
            pauseDim.color = new Color(0f, 0f, 0f, 0.8f);
            pauseDim.raycastTarget = true;
            UiWidgets.Label(pauseRoot.transform, "Title", "Pauza", 52f, new Vector2(0f, 200f), new Vector2(900f, 90f));
            var resume = UiWidgets.Button(pauseRoot.transform, "Resume", "Pokračovat", new Vector2(0f, 40f));
            var pauseSettings = UiWidgets.Button(pauseRoot.transform, "SettingsButton", "Nastavení", new Vector2(0f, -40f));
            var toMenu = UiWidgets.Button(pauseRoot.transform, "MainMenu", "Hlavní menu", new Vector2(0f, -120f));
            pauseRoot.transform.SetAsLastSibling();
            var settingsPanel = UiWidgets.SettingsPanel(canvas);
            canvas.transform.Find("Settings").SetAsLastSibling();
            pauseRoot.SetActive(false);

            // Ending screen: last child, so it covers everything else.
            var endGo = FindOrCreateChild(canvas.transform, "Ending");
            endGo.transform.SetAsLastSibling();
            var endRect = GetOrAdd<RectTransform>(endGo);
            endRect.anchorMin = Vector2.zero;
            endRect.anchorMax = Vector2.one;
            endRect.offsetMin = endRect.offsetMax = Vector2.zero;
            var black = GetOrAdd<Image>(endGo);
            black.color = Color.black;
            black.raycastTarget = false;
            var endGroup = GetOrAdd<CanvasGroup>(endGo);
            endGroup.alpha = 0f;
            endGroup.interactable = false;
            endGroup.blocksRaycasts = false;

            TextMeshProUGUI Line(string name, float y, float size, float width, float height)
            {
                var go = FindOrCreateChild(endGo.transform, name);
                var rect = GetOrAdd<RectTransform>(go);
                rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
                rect.sizeDelta = new Vector2(width, height);
                rect.anchoredPosition = new Vector2(0f, y);
                var t = GetOrAdd<TextMeshProUGUI>(go);
                t.fontSize = size;
                t.alignment = TextAlignmentOptions.Center;
                t.color = new Color(0.92f, 0.9f, 0.85f, 1f);
                t.raycastTarget = false;
                t.textWrappingMode = TextWrappingModes.Normal;
                return t;
            }

            var endTitle = Line("Title", 150f, 56f, 1400f, 90f);
            var endBody = Line("Body", -20f, 30f, 1200f, 260f);
            var endHint = Line("Hint", -260f, 24f, 1200f, 50f);
            endHint.text = "Enter  Nové kolo (jiný dům)      R  Stejný dům";
            endHint.color = new Color(0.7f, 0.68f, 0.64f, 1f);
            var endView = GetOrAdd<EndingView>(canvas);
            SetRef(endView, "group", endGroup);
            SetRef(endView, "title", endTitle);
            SetRef(endView, "body", endBody);
            SetRef(endView, "hint", endHint);
            SetRef(endView, "player", player);

            var pause = GetOrAdd<PauseMenu>(canvas);
            SetRef(pause, "root", pauseRoot);
            SetRef(pause, "resume", resume);
            SetRef(pause, "settings", pauseSettings);
            SetRef(pause, "mainMenu", toMenu);
            SetRef(pause, "settingsPanel", settingsPanel);
            SetRef(pause, "story", storyView);
            SetRef(pause, "ending", endView);
            SetRef(pause, "player", player);
        }
    }
}
