using System;
using GameEngine.Core.Config;
using GameEngine.Core.Events;
using GameEngine.Core.Managers;
using GameEngine.Core.Random;
using GameEngine.Core.State;
using GameEngine.Core.Time;

namespace GameEngine.Core
{
    /// <summary>
    /// Headless, UI-free entry point orchestrating all palace management simulation modules.
    /// Designed for Unity (.NET Standard 2.1) and standalone CLI/test execution.
    /// </summary>
    public sealed class SimulationEngine
    {
        private readonly SimulationContext _context;

        public GameConfigDatabase Config => _context.Config;
        public PlayerState State => _context.State;
        public ITimeProvider Time => _context.Time;
        public IRandomProvider Random => _context.Random;
        public GameEventBus Events => _context.Events;

        public SaveManager SaveManager { get; }
        public RetainerManager Retainers { get; }
        public LevyManager Levies { get; }
        public CampaignManager Campaign { get; }
        public HeirManager Heirs { get; }
        public ConsortManager Consorts { get; }
        public AcademyManager Academy { get; }
        public GachaManager Gacha { get; }
        public OfflineProgressCalculator OfflineProgress { get; }

        public SimulationEngine(
            GameConfigDatabase config,
            PlayerState initialState = null,
            ITimeProvider timeProvider = null,
            IRandomProvider randomProvider = null,
            GameEventBus eventBus = null)
        {
            if (config == null) throw new ArgumentNullException(nameof(config));

            ITimeProvider time = timeProvider ?? new SystemTimeProvider();
            IRandomProvider random = randomProvider ?? new SystemRandomProvider();
            GameEventBus events = eventBus ?? new GameEventBus();
            PlayerState state = initialState ?? PlayerState.CreateNew(config, time.GetCurrentUnixTimeSeconds());

            _context = new SimulationContext(config, state, time, random, events);

            SaveManager = new SaveManager();
            Retainers = new RetainerManager(_context);
            Levies = new LevyManager(_context, Retainers);
            Campaign = new CampaignManager(_context, Retainers);
            Heirs = new HeirManager(_context, Retainers);
            Consorts = new ConsortManager(_context, Retainers, Heirs);
            Academy = new AcademyManager(_context, Retainers);
            Gacha = new GachaManager(_context, Retainers, Consorts);
            OfflineProgress = new OfflineProgressCalculator(_context, Levies, Consorts, Academy, Heirs);
        }

        public static SimulationEngine CreateFromDataDirectory(
            string dataDirectoryPath,
            ITimeProvider timeProvider = null,
            IRandomProvider randomProvider = null)
        {
            GameConfigDatabase config = ConfigLoader.LoadFromDirectory(dataDirectoryPath);
            return new SimulationEngine(config, null, timeProvider, randomProvider);
        }

        public string SaveToJson()
        {
            return SaveManager.Serialize(State, Time);
        }

        public string SaveToJson(bool prettyPrint)
        {
            return SaveManager.Serialize(State, Time, prettyPrint);
        }

        public OfflineProgressReport LoadFromJson(string json, bool processOfflineProgress = true)
        {
            PlayerState loaded = SaveManager.Deserialize(json);
            _context.ReplaceState(loaded);
            Academy.EnsureSlotCount();
            Events.RaiseStateLoaded(loaded);

            if (processOfflineProgress)
            {
                return OfflineProgress.ProcessOfflineProgress();
            }

            return null;
        }

        public OfflineProgressReport ProcessOfflineProgress()
        {
            return OfflineProgress.ProcessOfflineProgress();
        }

        /// <summary>
        /// Synchronizes timestamp-based charges and completes any expired Academy timers without requiring frame updates.
        /// </summary>
        public void SyncAllTimers()
        {
            Levies.SyncCharges(LevyType.Silver);
            Levies.SyncCharges(LevyType.Grain);
            Levies.SyncCharges(LevyType.Soldiers);
            Consorts.SyncVisitStamina();
            Consorts.SyncSummonEnergy();
            Academy.ProcessCompletedTimers();
        }

        /// <summary>
        /// Non-mutating, zero-allocation peek at the earliest Unix timestamp when any charge or Academy timer
        /// requires a SyncAllTimers() call, or null if all timers are full/idle.
        /// Useful in Unity to schedule timer syncs only when due rather than polling every frame.
        /// </summary>
        public long? GetNextTimerExpiryUnixTime(bool includeHeirCooldowns = false)
        {
            long? earliest = null;

            ConsiderTimestamp(ref earliest, Levies.PeekNextChargeUnixTime(LevyType.Silver));
            ConsiderTimestamp(ref earliest, Levies.PeekNextChargeUnixTime(LevyType.Grain));
            ConsiderTimestamp(ref earliest, Levies.PeekNextChargeUnixTime(LevyType.Soldiers));
            ConsiderTimestamp(ref earliest, Consorts.PeekNextVisitStaminaUnixTime());
            ConsiderTimestamp(ref earliest, Consorts.PeekNextSummonEnergyUnixTime());
            ConsiderTimestamp(ref earliest, Academy.PeekNextCompletionUnixTime());

            if (includeHeirCooldowns)
            {
                ConsiderTimestamp(ref earliest, Heirs.PeekNextNurtureExpiryUnixTime());
            }

            return earliest;
        }

        /// <summary>
        /// Returns true when at least one charge regeneration or Academy training timer has reached its expiry timestamp.
        /// </summary>
        public bool HasPendingTimerExpiry()
        {
            long? next = GetNextTimerExpiryUnixTime(includeHeirCooldowns: false);
            return next.HasValue && Time.GetCurrentUnixTimeSeconds() >= next.Value;
        }

        /// <summary>
        /// Runs SyncAllTimers() only when a timer is actually due. Returns true if a sync was executed.
        /// </summary>
        public bool SyncTimersIfDue()
        {
            if (!HasPendingTimerExpiry())
            {
                return false;
            }

            SyncAllTimers();
            return true;
        }

        private static void ConsiderTimestamp(ref long? earliest, long? candidate)
        {
            if (!candidate.HasValue) return;
            if (!earliest.HasValue || candidate.Value < earliest.Value)
            {
                earliest = candidate.Value;
            }
        }
    }
}
