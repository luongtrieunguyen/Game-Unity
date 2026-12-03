using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace NeonSurvivor
{
    /// <summary>
    /// Bootstraps the Neon Survivor 2D arena, URP Bloom, player, pools, spawner, audio, and HUD
    /// on initial Play and on every subsequent SceneManager.LoadScene restart.
    /// </summary>
    public class GameBootstrap : MonoBehaviour
    {
        private static bool _hooked;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            _hooked = false;
            VectorSprites.ClearCache();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void RegisterSceneHook()
        {
            if (_hooked) return;
            _hooked = true;
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (FindAnyObjectByType<GameBootstrap>() == null && FindAnyObjectByType<GameLoop>() == null)
            {
                var go = new GameObject("GameBootstrap");
                go.AddComponent<GameBootstrap>();
            }
        }

        private void Awake()
        {
            if (FindAnyObjectByType<GameLoop>() != null)
            {
                Destroy(gameObject);
                return;
            }
            BuildGameWorld();
        }

        private void BuildGameWorld()
        {
            // 1. Core Loop
            var loopGo = new GameObject("GameLoop");
            var gameLoop = loopGo.AddComponent<GameLoop>();

            // 2. Camera & URP Post-Processing (Bloom + Vignette)
            Camera cam = Camera.main;
            if (cam == null)
            {
                var camGo = new GameObject("Main Camera");
                camGo.tag = "MainCamera";
                cam = camGo.AddComponent<Camera>();
                camGo.AddComponent<AudioListener>();
            }

            cam.orthographic = true;
            cam.orthographicSize = 7.2f;
            cam.backgroundColor = Palette.Floor;
            cam.clearFlags = CameraClearFlags.SolidColor;

            var urpCamData = cam.GetComponent<UniversalAdditionalCameraData>();
            if (urpCamData == null)
                urpCamData = cam.gameObject.AddComponent<UniversalAdditionalCameraData>();
            urpCamData.renderPostProcessing = true;

            var camFollow = cam.GetComponent<CameraFollow2D>();
            if (camFollow == null)
                camFollow = cam.gameObject.AddComponent<CameraFollow2D>();

            SetupPostProcessVolume();

            // 3. Arena Grid & Borders
            BuildArenaVisuals(gameLoop.ArenaHalfSize);

            // 4. Audio, VFX, Pools
            new GameObject("SynthAudio").AddComponent<SynthAudio>();
            new GameObject("FeedbackManager").AddComponent<FeedbackManager>();
            new GameObject("ProjectilePool").AddComponent<ProjectilePool>();
            var gemPool = new GameObject("ExpGemPool").AddComponent<ExpGemPool>();
            var spawner = new GameObject("EnemySpawner").AddComponent<EnemySpawner>();

            // 5. Player
            var playerGo = new GameObject("Player");
            var player = playerGo.AddComponent<PlayerController>();

            // Wire references
            gameLoop.BindPlayer(player);
            camFollow.BindTarget(player);
            gemPool.BindPlayer(player);
            spawner.BindPlayer(player.transform);

            // 6. EventSystem (Input System UI) + HUD
            EnsureEventSystem();
            var hud = new GameObject("GameHUD").AddComponent<GameHUD>();
            hud.Initialize(player);
        }

        private void SetupPostProcessVolume()
        {
            var volGo = new GameObject("PostProcessVolume");
            var vol = volGo.AddComponent<Volume>();
            vol.isGlobal = true;
            vol.priority = 10f;

            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            var bloom = profile.Add<Bloom>(true);
            bloom.threshold.Override(0.85f);
            bloom.intensity.Override(0.45f);
            bloom.scatter.Override(0.65f);

            var vignette = profile.Add<Vignette>(true);
            vignette.color.Override(Palette.Abyss);
            vignette.intensity.Override(0.24f);
            vignette.smoothness.Override(0.35f);

            vol.sharedProfile = profile;
        }

        private void BuildArenaVisuals(Vector2 halfSize)
        {
            var arenaRoot = new GameObject("Arena");

            var floorGo = new GameObject("FloorGrid");
            floorGo.transform.SetParent(arenaRoot.transform, false);
            var floorSr = floorGo.AddComponent<SpriteRenderer>();
            floorSr.sprite = VectorSprites.ArenaGridTile(128);
            floorSr.drawMode = SpriteDrawMode.Tiled;
            floorSr.size = halfSize * 2f;
            floorSr.sortingOrder = -20;

            // Glowing border rectangle
            var borderGo = new GameObject("ArenaBorder");
            borderGo.transform.SetParent(arenaRoot.transform, false);
            var lr = borderGo.AddComponent<LineRenderer>();
            lr.useWorldSpace = true;
            lr.loop = true;
            lr.positionCount = 4;
            lr.startWidth = 0.14f;
            lr.endWidth = 0.14f;
            lr.material = new Material(Shader.Find("Sprites/Default"));
            lr.startColor = Palette.ArenaBorder;
            lr.endColor = Palette.ArenaBorder;
            lr.sortingOrder = -10;
            lr.SetPositions(new[]
            {
                new Vector3(-halfSize.x, -halfSize.y, 0f),
                new Vector3(-halfSize.x,  halfSize.y, 0f),
                new Vector3( halfSize.x,  halfSize.y, 0f),
                new Vector3( halfSize.x, -halfSize.y, 0f)
            });
        }

        private void EnsureEventSystem()
        {
            var existing = FindAnyObjectByType<EventSystem>();
            if (existing != null)
            {
                if (existing.GetComponent<InputSystemUIInputModule>() == null)
                    existing.gameObject.AddComponent<InputSystemUIInputModule>().AssignDefaultActions();
                return;
            }

            var esGo = new GameObject("EventSystem");
            esGo.AddComponent<EventSystem>();
            var uiModule = esGo.AddComponent<InputSystemUIInputModule>();
            uiModule.AssignDefaultActions();
        }
    }
}
