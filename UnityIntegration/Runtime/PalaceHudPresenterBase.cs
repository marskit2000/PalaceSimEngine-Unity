using System.Collections.Generic;
using GameEngine.Core;
using GameEngine.Core.Events;
using GameEngine.Core.Math;
using GameEngine.Core.State;
using UnityEngine;

namespace PalaceSim.Unity
{
    /// <summary>
    /// Example event-driven Unity UI presenter base class.
    /// Subscribes to GameEventBus in OnEnable and unsubscribes in OnDisable to avoid leaked
    /// MonoBehaviour references and eliminate per-frame Update() polling / LINQ GC allocations.
    /// </summary>
    public abstract class PalaceHudPresenterBase : MonoBehaviour
    {
        [SerializeField] protected PalaceSimBootstrap bootstrap;

        // Reusable caller-owned buffer for zero-allocation heir queries.
        protected readonly List<HeirState> ActiveHeirBuffer = new List<HeirState>(8);

        protected SimulationEngine Engine => bootstrap != null ? bootstrap.Engine : null;

        protected virtual void OnEnable()
        {
            if (Engine == null) return;

            GameEventBus bus = Engine.Events;
            bus.OnCurrencyChanged += HandleCurrencyChanged;
            bus.OnCombatPowerChanged += HandleCombatPowerChanged;
            bus.OnOfficialRankChanged += HandleOfficialRankChanged;
            bus.OnStateLoaded += HandleStateLoaded;
            bus.OnOfflineProgressProcessed += HandleOfflineProgress;
            bootstrap.OnUiSecondTick += HandleUiSecondTick;
            bootstrap.OnTimersSynced += HandleTimersSynced;

            RefreshAllViews();
        }

        protected virtual void OnDisable()
        {
            if (Engine == null) return;

            GameEventBus bus = Engine.Events;
            bus.OnCurrencyChanged -= HandleCurrencyChanged;
            bus.OnCombatPowerChanged -= HandleCombatPowerChanged;
            bus.OnOfficialRankChanged -= HandleOfficialRankChanged;
            bus.OnStateLoaded -= HandleStateLoaded;
            bus.OnOfflineProgressProcessed -= HandleOfflineProgress;
            bootstrap.OnUiSecondTick -= HandleUiSecondTick;
            bootstrap.OnTimersSynced -= HandleTimersSynced;
        }

        /// <summary>
        /// Refreshes active heirs into ActiveHeirBuffer with zero heap allocations.
        /// </summary>
        protected int RefreshActiveHeirsZeroAlloc()
        {
            return Engine != null ? Engine.State.FillActiveHeirs(ActiveHeirBuffer) : 0;
        }

        protected abstract void RefreshAllViews();
        protected virtual void HandleCurrencyChanged(CurrencyChangedEventArgs args) { }
        protected virtual void HandleCombatPowerChanged(BigNumber newCombatPower) { }
        protected virtual void HandleOfficialRankChanged(OfficialRankChangedEventArgs args) { }
        protected virtual void HandleStateLoaded(PlayerState state) => RefreshAllViews();
        protected virtual void HandleOfflineProgress(OfflineProgressReport report) => RefreshAllViews();
        protected virtual void HandleUiSecondTick(long currentUnixTimeSeconds) { }
        protected virtual void HandleTimersSynced() => RefreshAllViews();
    }
}
