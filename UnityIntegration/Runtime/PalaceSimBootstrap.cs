using System;
using System.IO;
using GameEngine.Core;
using GameEngine.Core.Config;
using GameEngine.Core.Events;
using UnityEngine;

namespace PalaceSim.Unity
{
    /// <summary>
    /// Unity lifecycle host for SimulationEngine.
    /// - Loads JSON configs from TextAssets via ConfigLoader.LoadFromJsonStrings (Android/WebGL safe)
    /// - Persists compact JSON atomically to Application.persistentDataPath (or PlayerPrefs on WebGL)
    /// - Syncs timers only when due and emits a lightweight 1 Hz UI tick instead of per-frame polling
    /// - Auto-saves on pause/quit and processes offline progress on resume
    /// </summary>
    public sealed class PalaceSimBootstrap : MonoBehaviour
    {
        [Header("Configuration")]
        [SerializeField] private PalaceGameDataAsset gameDataAsset;
        [SerializeField] private string saveFileName = "palace_save.json";
        [SerializeField] private bool autoLoadOnAwake = true;
        [SerializeField] private bool autoSaveOnPauseAndQuit = true;
        [SerializeField] private float uiTimerTickIntervalSeconds = 1.0f;

        private const string WebGlSaveKey = "PalaceSim_SaveJson";

        public SimulationEngine Engine { get; private set; }
        public UnityServerTimeProvider TimeProvider { get; private set; }
        public OfflineProgressReport LastOfflineReport { get; private set; }

        /// <summary>
        /// Fired once per uiTimerTickIntervalSeconds (default 1 Hz) so countdown labels can refresh
        /// without polling SimulationEngine every frame.
        /// </summary>
        public event Action<long> OnUiSecondTick;

        /// <summary>
        /// Fired after timers expire and SyncAllTimers() executes.
        /// </summary>
        public event Action OnTimersSynced;

        private float _uiTickAccumulator;
        private string SaveFilePath => Path.Combine(Application.persistentDataPath, saveFileName);

        private void Awake()
        {
            if (gameDataAsset != null)
            {
                Initialize(gameDataAsset.LoadDatabase(), loadExistingSave: autoLoadOnAwake);
            }
        }

        /// <summary>
        /// Initializes the simulation engine with a loaded GameConfigDatabase (from PalaceGameDataAsset,
        /// Addressables, or Remote Config).
        /// </summary>
        public void Initialize(
            GameConfigDatabase configDatabase,
            long? serverUnixTimeSeconds = null,
            bool loadExistingSave = true)
        {
            if (configDatabase == null) throw new ArgumentNullException(nameof(configDatabase));

            TimeProvider = new UnityServerTimeProvider(serverUnixTimeSeconds);
            Engine = new SimulationEngine(configDatabase, initialState: null, timeProvider: TimeProvider);

            if (loadExistingSave)
            {
                TryLoadSave(processOfflineProgress: true);
            }
        }

        /// <summary>
        /// Updates the monotonic clock anchor from a trusted backend timestamp and immediately syncs due timers.
        /// </summary>
        public void SyncServerTime(long serverUnixTimeSeconds)
        {
            if (TimeProvider == null || Engine == null) return;
            TimeProvider.SyncWithServerUnixTime(serverUnixTimeSeconds);
            if (Engine.SyncTimersIfDue())
            {
                OnTimersSynced?.Invoke();
            }
        }

        private void Update()
        {
            if (Engine == null) return;

            _uiTickAccumulator += Time.unscaledDeltaTime;
            if (_uiTickAccumulator < uiTimerTickIntervalSeconds)
            {
                return;
            }

            _uiTickAccumulator %= uiTimerTickIntervalSeconds;

            // Zero-allocation check: only invokes SyncAllTimers() when an expiry timestamp is actually reached.
            if (Engine.SyncTimersIfDue())
            {
                OnTimersSynced?.Invoke();
            }

            OnUiSecondTick?.Invoke(TimeProvider.GetCurrentUnixTimeSeconds());
        }

        public void SaveNow()
        {
            if (Engine == null) return;

#if UNITY_WEBGL && !UNITY_EDITOR
            string json = Engine.SaveToJson(prettyPrint: false);
            PlayerPrefs.SetString(WebGlSaveKey, json);
            PlayerPrefs.Save();
#else
            Engine.SaveManager.SaveToFile(Engine.State, SaveFilePath, Engine.Time, prettyPrint: false);
#endif
        }

        public bool TryLoadSave(bool processOfflineProgress = true)
        {
            if (Engine == null) return false;

            string json = null;

#if UNITY_WEBGL && !UNITY_EDITOR
            if (PlayerPrefs.HasKey(WebGlSaveKey))
            {
                json = PlayerPrefs.GetString(WebGlSaveKey);
            }
#else
            if (File.Exists(SaveFilePath))
            {
                json = File.ReadAllText(SaveFilePath);
            }
#endif

            if (string.IsNullOrWhiteSpace(json))
            {
                return false;
            }

            LastOfflineReport = Engine.LoadFromJson(json, processOfflineProgress);
            return true;
        }

        private void OnApplicationPause(bool pauseStatus)
        {
            if (Engine == null) return;

            if (pauseStatus)
            {
                if (autoSaveOnPauseAndQuit)
                {
                    SaveNow();
                }
            }
            else
            {
                // Resuming from background: sync any timers or charges that completed while suspended.
                if (Engine.SyncTimersIfDue())
                {
                    OnTimersSynced?.Invoke();
                }
            }
        }

        private void OnApplicationQuit()
        {
            if (Engine != null && autoSaveOnPauseAndQuit)
            {
                SaveNow();
            }
        }
    }
}
