let currentState = null;
let activeTab = 'levies';
let toastTimer = null;

function formatSec(sec) {
  if (!sec || sec <= 0) return 'Ready';
  const h = Math.floor(sec / 3600);
  const m = Math.floor((sec % 3600) / 60);
  const s = sec % 60;
  if (h > 0) return `${h}h ${m}m ${s}s`;
  if (m > 0) return `${m}m ${s}s`;
  return `${s}s`;
}

function escapeHtml(str) {
  if (str === null || str === undefined) return '';
  return String(str)
    .replace(/&/g, '&amp;')
    .replace(/</g, '&lt;')
    .replace(/>/g, '&gt;')
    .replace(/"/g, '&quot;');
}

function showToast(message, success = true) {
  const el = document.getElementById('toast');
  el.textContent = message;
  el.className = 'toast' + (success ? '' : ' error');
  if (toastTimer) clearTimeout(toastTimer);
  toastTimer = setTimeout(() => el.classList.add('hidden'), 4000);
}

function switchTab(tabId) {
  activeTab = tabId;
  document.querySelectorAll('.tab-btn').forEach(b => {
    b.classList.toggle('active', b.dataset.tab === tabId);
  });
  document.querySelectorAll('.tab-panel').forEach(p => {
    p.classList.toggle('active', p.id === 'tab-' + tabId);
  });
}

async function fetchState() {
  const res = await fetch('/api/state');
  const data = await res.json();
  render(data);
}

async function postAction(url, body = null) {
  const opts = { method: 'POST', headers: {} };
  if (body !== null) {
    opts.headers['Content-Type'] = 'application/json';
    opts.body = JSON.stringify(body);
  }
  const res = await fetch(url, opts);
  const data = await res.json();
  render(data);
}

function advanceTime(seconds, simulateOfflineReload) {
  postAction('/api/time/advance', { seconds, simulateOfflineReload });
}

function resetGame() {
  if (!confirm('Reset the simulation to a brand new game?')) return;
  postAction('/api/game/reset');
}

async function openSaveModal() {
  const res = await fetch('/api/save/export');
  const data = await res.json();
  document.getElementById('saveJsonText').value = data.json;
  document.getElementById('saveModal').classList.remove('hidden');
}

function closeSaveModal() {
  document.getElementById('saveModal').classList.add('hidden');
}

function copySaveJson() {
  const txt = document.getElementById('saveJsonText');
  txt.select();
  navigator.clipboard?.writeText(txt.value);
  showToast('Copied PlayerState JSON to clipboard.', true);
}

async function importSaveJson() {
  const json = document.getElementById('saveJsonText').value;
  const processOffline = document.getElementById('chkProcessOffline').checked;
  await postAction('/api/save/import', { json, processOffline });
  closeSaveModal();
}

function assignAcademySlot(slotIndex) {
  const sel = document.getElementById(`academy-select-${slotIndex}`);
  if (!sel || !sel.value) return;
  postAction('/api/academy/assign', { slotIndex, retainerId: sel.value });
}

function render(data) {
  currentState = data;
  if (data.toast && data.toast.message) {
    showToast(data.toast.message, data.toast.success);
  }

  // Top bar
  const p = data.player;
  document.getElementById('rankTitle').textContent = p.rankTitle;
  document.getElementById('prestigeVal').textContent = p.prestige;
  document.getElementById('nextRankSpan').textContent = p.nextRankTitle
    ? ` / ${p.nextRankPrestige} for ${p.nextRankTitle}`
    : ' (Max Rank)';
  document.getElementById('powerVal').textContent = p.combatPower;
  document.getElementById('attrForce').textContent = p.force;
  document.getElementById('attrInt').textContent = p.intelligence;
  document.getElementById('attrPol').textContent = p.politics;
  document.getElementById('attrCha').textContent = p.charisma;
  document.getElementById('heirBonusVal').textContent = p.heirPermanentBonusTotal;

  document.getElementById('curSilver').textContent = p.silver;
  document.getElementById('curGrain').textContent = p.grain;
  document.getElementById('curSoldiers').textContent = p.soldiers;
  document.getElementById('curGems').textContent = p.gems;

  document.getElementById('clockVal').textContent = data.clock.formatted;
  document.getElementById('clockOffset').textContent = data.clock.offsetLabel;

  renderLevies(data.levies);
  renderRetainers(data.retainers);
  renderCampaign(data.campaign, p.soldiers);
  renderConsorts(data.consorts);
  renderHeirs(data.heirs);
  renderAcademy(data.academy, data.retainers.owned);
  renderGacha(data.gacha);
  renderEventLog(data.events);
}

function renderLevies(levies) {
  const container = document.getElementById('leviesGrid');
  container.innerHTML = levies.map(l => `
    <div class="card">
      <div class="card-head">
        <div class="portrait-box">${escapeHtml(l.type.slice(0, 3).toUpperCase())}</div>
        <div>
          <div class="card-title">${escapeHtml(l.type)} Levy</div>
          <div class="card-subtitle">Scales with ${escapeHtml(l.scalingAttr)}</div>
        </div>
      </div>
      <div class="kv-row"><span>Charges</span><strong>${l.charges} / ${l.maxCharges}</strong></div>
      <div class="kv-row"><span>Next Charge</span><strong>${formatSec(l.secondsUntilNext)}</strong></div>
      <div class="kv-row"><span>Output / Levy</span><strong>${escapeHtml(l.effectiveOutput)}${l.effectiveOutput !== l.uncappedOutput ? ` (max ${escapeHtml(l.uncappedOutput)})` : ''}</strong></div>
      <button class="btn btn-primary" ${l.charges <= 0 ? 'disabled' : ''} onclick="postAction('/api/levy/${escapeHtml(l.type)}')">
        Collect ${escapeHtml(l.type)}
      </button>
    </div>
  `).join('');
}

function renderRetainers(retainers) {
  const container = document.getElementById('retainersGrid');
  container.innerHTML = retainers.owned.map((r, idx) => `
    <div class="card">
      <div class="card-head">
        <div class="portrait-box">R${idx + 1}</div>
        <div style="flex:1">
          <div class="card-title"><span class="rarity-badge rarity-${escapeHtml(r.rarity)}">${escapeHtml(r.rarity)}</span> ${escapeHtml(r.name)} <span class="card-subtitle">★${r.starLevel}/${r.maxStarLevel}</span></div>
          <div class="card-subtitle">${escapeHtml(r.title)} · Specialty: ${escapeHtml(r.specialty)}${r.inAcademy ? ' · [TRAINING]' : ''}</div>
        </div>
        <div style="text-align:right">
          <div class="card-title">${escapeHtml(r.power)}</div>
          <div class="card-subtitle">Power</div>
        </div>
      </div>
      <div class="kv-row">
        <span>Level: <strong>${r.level} / ${r.maxLevel}</strong></span>
        <span>Aptitude: <strong>${r.aptitude} (${r.aptitudeMultiplier.toFixed(1)}x)</strong></span>
        <span>Buff: <strong>+${r.consortBuffPercent}%</strong></span>
      </div>
      <div class="stat-chips">
        <div class="stat-chip"><span>FORCE</span><strong>${escapeHtml(r.force)}</strong></div>
        <div class="stat-chip"><span>INT</span><strong>${escapeHtml(r.intelligence)}</strong></div>
        <div class="stat-chip"><span>POL</span><strong>${escapeHtml(r.politics)}</strong></div>
        <div class="stat-chip"><span>CHA</span><strong>${escapeHtml(r.charisma)}</strong></div>
      </div>
      <div class="kv-row" style="font-size:12px;color:#495057">
        <span>Skill Lv.${r.skillLevel} (${r.skillXp}/${r.requiredSkillXp})</span>
        <span>Shards: <strong>${r.shardsOwned}</strong>${r.starLevel < r.maxStarLevel ? ` / ${r.nextStarShardCost}` : ' (MAX ★)'}</span>
      </div>
      <div class="btn-group">
        <button class="btn btn-primary" style="flex:1" ${r.canLevelUp ? '' : 'disabled'} onclick="postAction('/api/retainers/levelup', { retainerId: '${escapeHtml(r.id)}', count: 1 })">
          Level Up (+1) · ${escapeHtml(r.levelUpCost)} Silver
        </button>
        <button class="btn" ${r.canLevelUp ? '' : 'disabled'} onclick="postAction('/api/retainers/levelup', { retainerId: '${escapeHtml(r.id)}', count: 5 })">
          +5
        </button>
        <button class="btn btn-accent" ${r.canBreakthrough ? '' : 'disabled'} onclick="postAction('/api/retainers/breakthrough/${escapeHtml(r.id)}')">
          ★ Breakthrough
        </button>
      </div>
    </div>
  `).join('');

  const locked = document.getElementById('lockedRetainersGrid');
  if (retainers.locked.length === 0) {
    locked.innerHTML = '<div class="hint">All configured retainers unlocked!</div>';
  } else {
    locked.innerHTML = retainers.locked.map(r => `
      <div class="card locked">
        <div class="card-title"><span class="rarity-badge rarity-${escapeHtml(r.rarity)}">${escapeHtml(r.rarity)}</span> ${escapeHtml(r.name)}</div>
        <div class="card-subtitle">${escapeHtml(r.title)} · Base Apt ${r.baseAptitude} · ${escapeHtml(r.specialty)}</div>
        <div class="kv-row"><span>Shards</span><strong>${r.shardsOwned} / ${r.unlockShardCost}</strong></div>
        <div class="hint">${r.isGachaExclusive ? 'Unlock via Gacha Summon or Shards.' : 'Unlock via Campaign, Gacha, or Shards.'}</div>
        <button class="btn btn-sm btn-accent" ${r.canUnlockFromShards ? '' : 'disabled'} onclick="postAction('/api/retainers/recruit-shards/${escapeHtml(r.id)}')">
          Recruit (${r.unlockShardCost} Shards)
        </button>
      </div>
    `).join('');
  }
}

function renderCampaign(campaign, currentSoldiers) {
  const hero = document.getElementById('currentStageCard');
  if (!campaign.current) {
    hero.innerHTML = `
      <div>
        <div class="card-title">All ${campaign.totalStages} Campaign Stages Cleared!</div>
        <div class="hint">Add more stages in /Data/campaign_stages.json to extend progression.</div>
      </div>
    `;
  } else {
    const c = campaign.current;
    hero.innerHTML = `
      <div style="display:flex;gap:14px;align-items:center">
        <div class="portrait-box" style="width:64px;height:64px">BOSS<br>#${c.stageId}</div>
        <div>
          <div class="card-title">Stage ${c.stageId}: ${escapeHtml(c.name)}</div>
          <div class="card-subtitle">Enemy: <strong>${escapeHtml(c.enemyName)}</strong> · HP: <strong>${escapeHtml(c.enemyHp)}</strong></div>
          <div style="margin-top:6px;font-size:13px">
            Required Soldiers: <strong style="color:${c.canWin ? '#2b8a3e' : '#c92a2a'}">${escapeHtml(c.requiredSoldiers)}</strong>
            (You have: <strong>${escapeHtml(currentSoldiers)}</strong>)
          </div>
          <div class="hint" style="margin-top:4px">
            Rewards: +${escapeHtml(c.rewardSilver)} Silver, +${escapeHtml(c.rewardGrain)} Grain, +${escapeHtml(c.rewardPrestige)} Prestige, +${escapeHtml(c.rewardGems)} Gems
            ${c.unlockRetainerId ? ` · Unlocks <strong>${escapeHtml(c.unlockRetainerId)}</strong>` : ''}
          </div>
        </div>
      </div>
      <div>
        <button class="btn ${c.canWin ? 'btn-primary' : 'btn-danger'}" onclick="postAction('/api/campaign/challenge')">
          ${c.canWin ? 'Challenge Stage (Victory)' : 'Challenge Stage (Will Fail)'}
        </button>
      </div>
    `;
  }

  document.getElementById('stagesList').innerHTML = campaign.stages.map(s => `
    <div class="stage-pill ${s.status}">
      <div><strong>#${s.stageId} ${escapeHtml(s.name)}</strong> (${s.status.toUpperCase()})</div>
      <div>Enemy: ${escapeHtml(s.enemyName)} · HP ${escapeHtml(s.enemyHp)}</div>
      <div class="hint">+${escapeHtml(s.rewardSilver)} Silver · +${escapeHtml(s.rewardPrestige)} Prestige${s.unlockRetainerId ? ` · +${escapeHtml(s.unlockRetainerId)}` : ''}</div>
    </div>
  `).join('');
}

function renderConsorts(consorts) {
  document.getElementById('btnVisit').disabled = consorts.visitStamina <= 0;
  document.getElementById('btnSummon').disabled = consorts.summonEnergy <= 0 || consorts.owned.length === 0;

  document.getElementById('consortMeters').innerHTML = `
    <div class="meter-box">Visit Stamina: <strong>${consorts.visitStamina} / ${consorts.maxVisitStamina}</strong> (Next: ${formatSec(consorts.visitNextSeconds)})</div>
    <div class="meter-box">Summon Energy: <strong>${consorts.summonEnergy} / ${consorts.maxSummonEnergy}</strong> (Next: ${formatSec(consorts.summonNextSeconds)})</div>
  `;

  document.getElementById('consortsGrid').innerHTML = consorts.owned.map((c, idx) => {
    const pct = Math.min(100, (c.intimacyXp / c.intimacyXpPerLevel) * 100);
    return `
      <div class="card">
        <div class="card-head">
          <div class="portrait-box">C${idx + 1}</div>
          <div>
            <div class="card-title"><span class="rarity-badge rarity-${escapeHtml(c.rarity)}">${escapeHtml(c.rarity)}</span> ${escapeHtml(c.name)} <span class="card-subtitle">★${c.starLevel}/${c.maxStarLevel}</span></div>
            <div class="card-subtitle">${escapeHtml(c.title)} · Buff: <strong>+${c.buffPercent}%</strong></div>
          </div>
        </div>
        <div class="kv-row">
          <span>Intimacy: <strong>${c.intimacy}</strong></span>
          <span>Charm: <strong>${c.charm}</strong></span>
          <span>XP: <strong>${c.intimacyXp}/${c.intimacyXpPerLevel}</strong></span>
        </div>
        <div class="progress-bar"><div class="progress-fill" style="width:${pct}%"></div></div>
        <div class="kv-row" style="font-size:12px">
          <span>Shards: <strong>${c.shardsOwned}</strong>${c.starLevel < c.maxStarLevel ? ` / ${c.nextStarShardCost}` : ' (MAX ★)'}</span>
          <button class="btn btn-sm btn-accent" ${c.canBreakthrough ? '' : 'disabled'} onclick="postAction('/api/consorts/breakthrough/${escapeHtml(c.id)}')">★ Breakthrough</button>
        </div>
        <div class="hint">Linked Retainers: ${c.linkedRetainers.map(escapeHtml).join(', ')}</div>
      </div>
    `;
  }).join('');

  const locked = document.getElementById('lockedConsortsGrid');
  if (consorts.locked.length === 0) {
    locked.innerHTML = '<div class="hint">All configured consorts unlocked!</div>';
  } else {
    locked.innerHTML = consorts.locked.map(c => `
      <div class="card locked">
        <div class="card-title"><span class="rarity-badge rarity-${escapeHtml(c.rarity)}">${escapeHtml(c.rarity)}</span> ${escapeHtml(c.name)}</div>
        <div class="card-subtitle">${escapeHtml(c.title)}</div>
        <div class="kv-row"><span>Shards</span><strong>${c.shardsOwned} / ${c.unlockShardCost}</strong></div>
        <div class="hint">${c.isGachaExclusive ? 'Unlock via Gacha or Shards.' : 'Unlock via Visit, Gacha, or Shards.'} · Links: ${c.linkedRetainers.join(', ')}</div>
        <button class="btn btn-sm btn-accent" ${c.canUnlockFromShards ? '' : 'disabled'} onclick="postAction('/api/consorts/recruit-shards/${escapeHtml(c.id)}')">
          Recruit (${c.unlockShardCost} Shards)
        </button>
      </div>
    `).join('');
  }
}

function renderHeirs(heirs) {
  document.getElementById('activeHeirsTitle').textContent = `Active Heirs (${heirs.active.length} / ${heirs.maxActive} slots)`;
  const activeEl = document.getElementById('activeHeirsGrid');
  if (heirs.active.length === 0) {
    activeEl.innerHTML = '<div class="hint">No active heirs. Use Random Summon in the Consorts tab to birth new heirs.</div>';
  } else {
    activeEl.innerHTML = heirs.active.map(h => {
      const pct = Math.min(100, (h.currentXp / h.requiredXp) * 100);
      return `
        <div class="card">
          <div class="card-head">
            <div class="portrait-box">HEIR</div>
            <div>
              <div class="card-title">${escapeHtml(h.name)}</div>
              <div class="card-subtitle">Mother: ${escapeHtml(h.motherName)}</div>
            </div>
          </div>
          <div class="kv-row"><span>Growth XP</span><strong>${h.currentXp} / ${h.requiredXp}</strong></div>
          <div class="progress-bar"><div class="progress-fill" style="width:${pct}%"></div></div>
          <div class="kv-row"><span>Nurture Timer</span><strong>${h.isReady ? 'READY' : formatSec(h.cooldownRemaining)}</strong></div>
          <button class="btn btn-primary" ${h.isReady ? '' : 'disabled'} onclick="postAction('/api/heirs/nurture/${escapeHtml(h.id)}')">
            Nurture Heir
          </button>
        </div>
      `;
    }).join('');
  }

  document.getElementById('adultHeirsTitle').textContent = `Graduated Adult Heirs (${heirs.adult.length})`;
  const adultEl = document.getElementById('adultHeirsGrid');
  if (heirs.adult.length === 0) {
    adultEl.innerHTML = '<div class="hint">No graduated heirs yet.</div>';
  } else {
    adultEl.innerHTML = heirs.adult.map(h => `
      <div class="card">
        <div class="card-title">${escapeHtml(h.name)} [ADULT]</div>
        <div class="card-subtitle">Mother: ${escapeHtml(h.motherName)}</div>
        <div class="kv-row"><span>Permanent Bonus</span><strong>+${escapeHtml(h.bonusPerAttr)} each (+${escapeHtml(h.totalBonus)} total)</strong></div>
      </div>
    `).join('');
  }
}

function renderAcademy(academy, ownedRetainers) {
  document.getElementById('academyHint').textContent =
    `Training duration: ${formatSec(academy.durationSeconds)} · Rewards: +${academy.rewardSkillXp} SkillXP & +${academy.rewardAptitudeXp} AptitudeXP.`;

  if (document.activeElement && document.activeElement.id && document.activeElement.id.startsWith('academy-select-')) {
    return;
  }

  const prevSelections = {};
  academy.slots.forEach(s => {
    const existing = document.getElementById(`academy-select-${s.slotIndex}`);
    if (existing) prevSelections[s.slotIndex] = existing.value;
  });

  const freeRetainers = ownedRetainers.filter(r => !r.inAcademy);
  const optionsHtml = freeRetainers.map(r =>
    `<option value="${escapeHtml(r.id)}">${escapeHtml(r.name)} (Lv.${r.level}, Apt.${r.aptitude})</option>`
  ).join('');

  document.getElementById('academyGrid').innerHTML = academy.slots.map(s => {
    if (s.isOccupied) {
      return `
        <div class="card">
          <div class="card-head">
            <div class="portrait-box">SLOT ${s.slotIndex + 1}</div>
            <div>
              <div class="card-title">${escapeHtml(s.retainerName)}</div>
              <div class="card-subtitle">Training in progress</div>
            </div>
          </div>
          <div class="kv-row"><span>Remaining</span><strong>${s.isComplete ? 'COMPLETED' : formatSec(s.remainingSeconds)}</strong></div>
          <div class="kv-row"><span>Reward</span><strong>+${s.rewardSkillXp} SkillXP / +${s.rewardAptitudeXp} AptXP</strong></div>
          <button class="btn btn-primary" ${s.isComplete ? '' : 'disabled'} onclick="postAction('/api/academy/collect')">
            ${s.isComplete ? 'Collect Training Rewards' : 'Training... (Use +3h to skip)'}
          </button>
        </div>
      `;
    }

    return `
      <div class="card">
        <div class="card-head">
          <div class="portrait-box">SLOT ${s.slotIndex + 1}</div>
          <div>
            <div class="card-title">Empty Training Slot</div>
            <div class="card-subtitle">Select a Retainer to train</div>
          </div>
        </div>
        <select id="academy-select-${s.slotIndex}">
          ${optionsHtml || '<option value="">No available retainers</option>'}
        </select>
        <button class="btn btn-primary" ${freeRetainers.length === 0 ? 'disabled' : ''} onclick="assignAcademySlot(${s.slotIndex})">
          Assign Retainer
        </button>
      </div>
    `;
  }).join('');

  academy.slots.forEach(s => {
    const sel = document.getElementById(`academy-select-${s.slotIndex}`);
    if (sel && prevSelections[s.slotIndex] && freeRetainers.some(r => r.id === prevSelections[s.slotIndex])) {
      sel.value = prevSelections[s.slotIndex];
    }
  });
}

function renderGacha(gacha) {
  if (!gacha) return;
  document.getElementById('gachaBannersGrid').innerHTML = gacha.banners.map(b => `
    <div class="card">
      <div class="card-title">${escapeHtml(b.name)}</div>
      <div class="card-subtitle">${escapeHtml(b.description)}</div>
      <div class="kv-row">
        <span>Rates:</span>
        <strong>UR ${b.effectiveUrRatePct}% · SSR ${b.ssrRatePct}% · SR ${b.srRatePct}% · Rare ${b.rareRatePct}% · Common ${b.commonRatePct}%</strong>
      </div>
      <div class="kv-row">
        <span>UR Pity: <strong>${b.pullsSinceLastUR} / ${b.urHardPity}</strong> (Soft @ ${b.urSoftPityStart})</span>
        <span>SSR Pity: <strong>${b.pullsSinceLastSSR} / ${b.ssrHardPity}</strong></span>
      </div>
      <div class="kv-row">
        <span>${escapeHtml(b.ticketDisplayName)}: <strong>${b.ownedTickets}</strong></span>
        <span>Gems: <strong>${escapeHtml(b.gemCostPerPull)}</strong> (10x: <strong>${escapeHtml(b.tenPullGemCost)}</strong>)${b.guaranteedFeaturedUR ? ' · <strong>NEXT UR FEATURED!</strong>' : ''}</span>
      </div>
      <div class="btn-group">
        <button class="btn btn-accent" ${b.freePullAvailable ? '' : 'disabled'} onclick="postAction('/api/gacha/pull', { bannerId: '${escapeHtml(b.id)}', count: 1, paymentMode: 'FreePull' })">
          ${b.freePullAvailable ? 'Daily Free Pull' : 'Free in ' + formatSec(b.freePullCooldownSec)}
        </button>
        <button class="btn btn-primary" onclick="postAction('/api/gacha/pull', { bannerId: '${escapeHtml(b.id)}', count: 1, paymentMode: 'AutoTicketsFirst' })">
          Pull 1x
        </button>
        <button class="btn btn-primary" onclick="postAction('/api/gacha/pull', { bannerId: '${escapeHtml(b.id)}', count: 10, paymentMode: 'AutoTicketsFirst' })">
          ${b.tenPullBonusPulls > 0 ? `Pull 10x (+${b.tenPullBonusPulls} Bonus)` : 'Pull 10x'}
        </button>
      </div>
    </div>
  `).join('');

  const resEl = document.getElementById('gachaResultsGrid');
  if (!gacha.lastBatch) {
    resEl.innerHTML = '<div class="hint">No pulls performed yet. Try a Free Pull or 10x Summon above!</div>';
  } else {
    resEl.innerHTML = gacha.lastBatch.results.map(r => `
      <div class="card pull-${escapeHtml(r.rarity)}">
        <div class="kv-row">
          <span class="rarity-badge rarity-${escapeHtml(r.rarity)}">${escapeHtml(r.rarity)}</span>
          <strong>${r.isNew ? 'NEW!' : (r.isDuplicate ? `DUPE -> +${r.shardsAwarded} Shards` : escapeHtml(r.rewardType))}</strong>
        </div>
        <div class="card-title">${escapeHtml(r.displayName)}</div>
        <div class="hint">${r.isBonusPull ? '🎁 BONUS PULL ' : ''}${r.isFeatured ? '★ FEATURED ' : ''}${r.triggeredPity ? '· PITY TRIGGERED' : ''}${r.rewardType === 'Shards' ? ` +${r.shardsAwarded} Shards` : ''}</div>
      </div>
    `).join('');
  }
}

function renderEventLog(events) {
  const el = document.getElementById('eventLog');
  el.innerHTML = events.map(e => `
    <div class="log-item ${escapeHtml(e.kind)}">
      <div class="log-meta">
        <strong>${escapeHtml(e.eventName)}</strong>
        <span>${escapeHtml(e.timeLabel)}</span>
      </div>
      <div>${escapeHtml(e.message)}</div>
    </div>
  `).join('');
}

// Initial load & lightweight 1-second live timer refresh (paused while Save modal is open)
fetchState();
setInterval(() => {
  const modalOpen = !document.getElementById('saveModal').classList.contains('hidden');
  if (!modalOpen) {
    fetchState().catch(() => {});
  }
}, 2000);
