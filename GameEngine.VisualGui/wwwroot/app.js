let currentState = null;
let currentRoom = 'map';
let toastTimer = null;

function esc(s) {
  if (s === null || s === undefined) return '';
  return String(s).replace(/&/g, '&amp;').replace(/</g, '&lt;').replace(/>/g, '&gt;').replace(/"/g, '&quot;');
}

function fmtSec(sec) {
  if (!sec || sec <= 0) return 'Ready';
  const h = Math.floor(sec / 3600);
  const m = Math.floor((sec % 3600) / 60);
  const s = sec % 60;
  if (h > 0) return `${h}h ${m}m ${s}s`;
  if (m > 0) return `${m}m ${s}s`;
  return `${s}s`;
}

function initStaticIcons() {
  document.getElementById('powerIcon').innerHTML = PalaceArt.icon('Power');
  document.getElementById('icoSilver').innerHTML = PalaceArt.icon('Silver');
  document.getElementById('icoGrain').innerHTML = PalaceArt.icon('Grain');
  document.getElementById('icoSoldiers').innerHTML = PalaceArt.icon('Soldiers');
  document.getElementById('icoGems').innerHTML = PalaceArt.icon('Gems');
}

function showToast(msg, ok = true) {
  const el = document.getElementById('toastBanner');
  el.textContent = msg;
  el.className = 'toast-banner' + (ok ? '' : ' error');
  if (toastTimer) clearTimeout(toastTimer);
  toastTimer = setTimeout(() => el.classList.add('hidden'), 3600);
}

function spawnPopups(items) {
  if (!items || !items.length) return;
  const layer = document.getElementById('floatingLayer');
  items.forEach((text, i) => {
    setTimeout(() => {
      const div = document.createElement('div');
      div.className = 'float-pop';
      div.textContent = text;
      layer.appendChild(div);
      setTimeout(() => div.remove(), 1950);
    }, i * 160);
  });
}

function openRoom(room) {
  currentRoom = room;
  document.querySelectorAll('.room-view').forEach(v => v.classList.toggle('active', v.id === 'view-' + room));
  document.querySelectorAll('.dock-btn').forEach(b => b.classList.toggle('active', b.dataset.room === room));
}

function toggleChronicle() {
  document.getElementById('chronicleDrawer').classList.toggle('hidden');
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
  if (!confirm('Begin a brand-new imperial tenure?')) return;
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

function closeDramaModal() {
  document.getElementById('dramaCard').classList.remove('wide');
  document.getElementById('dramaModal').classList.add('hidden');
}

function showDramaModal(html) {
  document.getElementById('dramaCard').innerHTML = html;
  document.getElementById('dramaModal').classList.remove('hidden');
}

function assignAcademySlot(slotIndex) {
  const sel = document.getElementById(`academy-select-${slotIndex}`);
  if (!sel || !sel.value) return;
  postAction('/api/academy/assign', { slotIndex, retainerId: sel.value });
}

function render(data) {
  currentState = data;
  if (data.toast && data.toast.message) showToast(data.toast.message, data.toast.success);
  if (data.floatingPopups && data.floatingPopups.length) spawnPopups(data.floatingPopups);

  const p = data.player;
  document.getElementById('lordPortraitBox').innerHTML = PalaceArt.lordPortrait(p.officialRank);
  document.getElementById('rankTitle').textContent = p.rankTitle;
  document.getElementById('powerVal').textContent = p.combatPower;
  document.getElementById('prestigeVal').textContent = p.prestige;
  document.getElementById('nextRankSpan').textContent = p.nextRankTitle ? ` / ${p.nextRankPrestige} (${p.nextRankTitle})` : ' (MAX)';
  document.getElementById('prestigeFill').style.width = `${p.prestigeProgressPct}%`;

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

  // Dock badges & Palace Map
  ['levies', 'retainers', 'campaign', 'consorts', 'heirs', 'academy', 'gacha'].forEach(key => {
    const el = document.getElementById('badge-' + key);
    if (!el) return;
    const val = data.badges[key] || 0;
    el.textContent = val > 99 ? '99+' : val;
    el.classList.toggle('show', val > 0);
  });

  document.getElementById('palaceMapContainer').innerHTML = PalaceArt.palaceMapSvg(data.badges);

  renderLevies(data.levies);
  renderRetainers(data.retainers);
  renderCampaign(data.campaign, p);
  renderConsorts(data.consorts);
  renderHeirs(data.heirs);
  renderAcademy(data.academy, data.retainers.owned);
  renderGacha(data.gacha);
  renderChronicle(data.events);

  // Dramatic pop-up modals for Gacha, Battle, Consort Visit/Summon, and Offline Report
  if (data.gachaReveal) {
    renderGachaRevealModal(data.gachaReveal);
  } else if (data.battleOutcome) {
    renderBattleModal(data.battleOutcome);
  } else if (data.encounter) {
    renderEncounterModal(data.encounter);
  } else if (data.offlineReport) {
    renderOfflineModal(data.offlineReport);
  }
}

function renderLevies(levies) {
  document.getElementById('leviesGrid').innerHTML = levies.map(l => {
    const pct = l.maxCharges > 0 ? (l.charges / l.maxCharges) * 100 : 0;
    const barClass = l.type === 'Grain' ? '' : (l.type === 'Soldiers' ? 'rose' : 'jade');
    return `
      <div class="parchment-card">
        <div class="card-top">
          <div class="portrait-box" style="display:flex;align-items:center;justify-content:center;background:#2a171c">
            <div style="width:42px;height:42px">${PalaceArt.icon(l.type)}</div>
          </div>
          <div>
            <div class="card-name">${esc(l.type)} Decree</div>
            <div class="card-sub">Scales with ${esc(l.scalingAttr)}</div>
          </div>
        </div>
        <div class="kv-line"><span>Charges</span><strong>${l.charges} / ${l.maxCharges}</strong></div>
        <div class="bar-track"><div class="bar-fill ${barClass}" style="width:${pct}%"></div></div>
        <div class="kv-line"><span>Next Charge</span><strong>${fmtSec(l.secondsUntilNext)}</strong></div>
        <div class="kv-line"><span>Output</span><strong>+${esc(l.effectiveOutput)}${l.effectiveOutput !== l.uncappedOutput ? ` (cap ${esc(l.uncappedOutput)})` : ''}</strong></div>
        <button class="btn-imperial btn-gold" ${l.charges <= 0 ? 'disabled' : ''} onclick="postAction('/api/levy/${esc(l.type)}')">
          Collect ${esc(l.type)}
        </button>
      </div>
    `;
  }).join('');
}

function starsHtml(starLevel, maxStar) {
  let out = '';
  for (let i = 0; i < maxStar; i++) out += i < starLevel ? '★' : '☆';
  return `<span class="stars-text">${out}</span>`;
}

function renderRetainers(retainers) {
  document.getElementById('retainersGrid').innerHTML = retainers.owned.map(r => `
    <div class="parchment-card">
      <div class="card-top">
        <div class="portrait-box">${PalaceArt.retainerPortrait(r.id, r.specialty, false)}</div>
        <div style="flex:1">
          <div class="card-name"><span class="rarity-tag rarity-${esc(r.rarity)}">${esc(r.rarity)}</span> ${esc(r.name)}</div>
          <div class="card-sub">${esc(r.title)} · ${esc(r.specialty)} · ${starsHtml(r.starLevel, r.maxStarLevel)}${r.inAcademy ? ' · 📚 Studying' : ''}</div>
          <div style="margin-top:4px;font-size:12px">
            <strong>Lv.${r.level}</strong>/${r.maxLevel} · Apt <strong>${r.aptitude}</strong> (${r.aptitudeMultiplier.toFixed(1)}x) · Buff <strong>+${r.consortBuffPercent}%</strong>
          </div>
        </div>
        <div style="text-align:right">
          <div class="card-name" style="color:#9b1c24">${esc(r.power)}</div>
          <div class="card-sub">Power</div>
        </div>
      </div>
      <div class="stat-grid-4">
        <div class="stat-pill"><small>FORCE</small><strong>${esc(r.force)}</strong></div>
        <div class="stat-pill"><small>INT</small><strong>${esc(r.intelligence)}</strong></div>
        <div class="stat-pill"><small>POL</small><strong>${esc(r.politics)}</strong></div>
        <div class="stat-pill"><small>CHA</small><strong>${esc(r.charisma)}</strong></div>
      </div>
      <div class="kv-line" style="font-size:12px;color:#6b5344">
        <span>Skill Lv.${r.skillLevel} (${r.skillXp}/${r.requiredSkillXp} XP)</span>
        <span>Shards: <strong>${r.shardsOwned}</strong>${r.starLevel < r.maxStarLevel ? `/${r.nextStarShardCost}` : ' MAX'}</span>
      </div>
      <div class="room-actions">
        <button class="btn-imperial btn-gold" style="flex:1" ${r.canLevelUp ? '' : 'disabled'} onclick="postAction('/api/retainers/levelup', { retainerId: '${esc(r.id)}', count: 1 })">
          Upgrade (+1) · ${esc(r.levelUpCost)}
        </button>
        <button class="btn-imperial btn-crimson" ${r.canLevelUp ? '' : 'disabled'} onclick="postAction('/api/retainers/levelup', { retainerId: '${esc(r.id)}', count: 5 })">
          +5
        </button>
        <button class="btn-imperial btn-jade" ${r.canBreakthrough ? '' : 'disabled'} onclick="postAction('/api/retainers/breakthrough/${esc(r.id)}')">
          ★ Ascend
        </button>
      </div>
    </div>
  `).join('');

  const locked = document.getElementById('lockedRetainersGrid');
  locked.innerHTML = retainers.locked.length === 0
    ? '<div style="color:#e2cfb6;font-size:13px">All retainers have joined your banner!</div>'
    : retainers.locked.map(r => `
        <div class="parchment-card locked-card">
          <div class="card-top">
            <div class="portrait-box">${PalaceArt.retainerPortrait(r.id, r.specialty, true)}</div>
            <div style="flex:1">
              <div class="card-name"><span class="rarity-tag rarity-${esc(r.rarity)}">${esc(r.rarity)}</span> ${esc(r.name)}</div>
              <div class="card-sub">${esc(r.title)} · Base Apt ${r.baseAptitude}</div>
              <div class="card-sub">${r.isGachaExclusive ? '🌟 Gacha Summon / Shards' : '🚩 Campaign / Gacha / Shards'} · Shards ${r.shardsOwned}/${r.unlockShardCost}</div>
            </div>
          </div>
          <button class="btn-imperial btn-jade" ${r.canUnlockFromShards ? '' : 'disabled'} onclick="postAction('/api/retainers/recruit-shards/${esc(r.id)}')">
            Recruit (${r.unlockShardCost} Shards)
          </button>
        </div>
      `).join('');
}

function renderCampaign(campaign, player) {
  const arena = document.getElementById('campaignArena');
  if (!campaign.current) {
    arena.innerHTML = `
      <div style="text-align:center;padding:16px">
        <h2 style="color:#ffe082;margin:0 0 6px 0">🏆 All ${campaign.totalStages} Campaign Stages Conquered!</h2>
        <p style="margin:0;color:#e2cfb6">The realm is unified under your rule. Add more stages in <code>/Data/campaign_stages.json</code> to continue.</p>
      </div>
    `;
  } else {
    const c = campaign.current;
    arena.innerHTML = `
      <div class="arena-versus">
        <div class="fighter-panel">
          <div class="fighter-portrait">${PalaceArt.lordPortrait(player.officialRank)}</div>
          <div>
            <div style="font-weight:700;font-size:16px;color:#ffe082">Imperial Army</div>
            <div style="font-size:13px">Total Force: <strong>${esc(player.force)}</strong></div>
            <div style="font-size:13px">Soldiers Ready: <strong>${esc(player.soldiers)}</strong></div>
          </div>
        </div>

        <div class="vs-emblem">
          <div class="vs-text">⚔ VS</div>
          <div style="font-size:12px;color:#e2cfb6;margin:4px 0">Stage ${c.stageId}: ${esc(c.name)}</div>
          <div style="font-size:12px;margin-bottom:10px">
            Est. Loss: <strong style="color:${c.canWin ? '#9ae6b4' : '#fc8181'}">${esc(c.requiredSoldiers)} Soldiers</strong>
          </div>
          <button class="btn-imperial ${c.canWin ? 'btn-gold' : 'btn-crimson'}" onclick="postAction('/api/campaign/challenge')">
            ${c.canWin ? '⚔ March to Battle' : '⚔ Attempt Battle (Low Soldiers)'}
          </button>
        </div>

        <div class="fighter-panel enemy">
          <div class="fighter-portrait">${PalaceArt.bossPortrait(c.stageId)}</div>
          <div>
            <div style="font-weight:700;font-size:16px;color:#feb2b2">${esc(c.enemyName)}</div>
            <div style="font-size:13px">Enemy HP: <strong>${esc(c.enemyHp)}</strong></div>
            <div style="font-size:12px;color:#e2cfb6;margin-top:4px">
              Loot: +${esc(c.rewardSilver)} Silver · +${esc(c.rewardPrestige)} Prestige
              ${c.unlockRetainerName ? `<br/>Recruits: <strong>${esc(c.unlockRetainerName)}</strong>` : ''}
            </div>
          </div>
        </div>
      </div>
    `;
  }

  document.getElementById('stagesTrail').innerHTML = campaign.stages.map(s => `
    <div class="stage-node ${s.status}">
      <div><strong>Stage ${s.stageId}: ${esc(s.name)}</strong></div>
      <div>${esc(s.enemyName)} · HP ${esc(s.enemyHp)}</div>
      <div style="color:#6b5344;margin-top:3px">Status: <strong>${s.status.toUpperCase()}</strong> · +${esc(s.rewardPrestige)} Prestige</div>
    </div>
  `).join('');
}

function renderConsorts(consorts) {
  document.getElementById('btnVisit').disabled = consorts.visitStamina <= 0;
  document.getElementById('btnSummon').disabled = consorts.summonEnergy <= 0 || consorts.owned.length === 0;

  document.getElementById('consortMeters').innerHTML = `
    <div class="meter-pill">🏮 Visit Stamina: <strong>${consorts.visitStamina} / ${consorts.maxVisitStamina}</strong> (Next: ${fmtSec(consorts.visitNextSeconds)})</div>
    <div class="meter-pill">✨ Summon Energy: <strong>${consorts.summonEnergy} / ${consorts.maxSummonEnergy}</strong> (Next: ${fmtSec(consorts.summonNextSeconds)})</div>
  `;

  document.getElementById('consortsGrid').innerHTML = consorts.owned.map(c => {
    const pct = Math.min(100, (c.intimacyXp / c.intimacyXpPerLevel) * 100);
    return `
      <div class="parchment-card">
        <div class="card-top">
          <div class="portrait-box">${PalaceArt.consortPortrait(c.id, false)}</div>
          <div style="flex:1">
            <div class="card-name"><span class="rarity-tag rarity-${esc(c.rarity)}">${esc(c.rarity)}</span> ${esc(c.name)}</div>
            <div class="card-sub">${esc(c.title)} · ${starsHtml(c.starLevel, c.maxStarLevel)}</div>
            <div style="font-size:12px;margin-top:4px;color:#9b1c24"><strong>+${c.buffPercent}%</strong> Retainer Buff</div>
          </div>
        </div>
        <div class="kv-line">
          <span>❤ Intimacy <strong>${c.intimacy}</strong></span>
          <span>✨ Charm <strong>${c.charm}</strong></span>
          <span>XP <strong>${c.intimacyXp}/${c.intimacyXpPerLevel}</strong></span>
        </div>
        <div class="bar-track"><div class="bar-fill rose" style="width:${pct}%"></div></div>
        <div class="kv-line" style="font-size:12px;align-items:center">
          <span>Shards: <strong>${c.shardsOwned}</strong>${c.starLevel < c.maxStarLevel ? `/${c.nextStarShardCost}` : ' MAX'}</span>
          <button class="btn-imperial btn-jade" style="padding:4px 10px;font-size:12px" ${c.canBreakthrough ? '' : 'disabled'} onclick="postAction('/api/consorts/breakthrough/${esc(c.id)}')">★ Ascend</button>
        </div>
        <div class="card-sub">Empowers: ${c.linkedRetainers.map(esc).join(', ')}</div>
      </div>
    `;
  }).join('');

  const locked = document.getElementById('lockedConsortsGrid');
  locked.innerHTML = consorts.locked.length === 0
    ? '<div style="color:#e2cfb6;font-size:13px">All companions reside in the Inner Pavilion!</div>'
    : consorts.locked.map(c => `
        <div class="parchment-card locked-card">
          <div class="card-top">
            <div class="portrait-box">${PalaceArt.consortPortrait(c.id, true)}</div>
            <div style="flex:1">
              <div class="card-name"><span class="rarity-tag rarity-${esc(c.rarity)}">${esc(c.rarity)}</span> ${esc(c.name)}</div>
              <div class="card-sub">${esc(c.title)}</div>
              <div class="card-sub">${c.isGachaExclusive ? '🌟 Gacha Summon / Shards' : '🏮 Visit / Gacha / Shards'} · Shards ${c.shardsOwned}/${c.unlockShardCost}</div>
            </div>
          </div>
          <button class="btn-imperial btn-jade" ${c.canUnlockFromShards ? '' : 'disabled'} onclick="postAction('/api/consorts/recruit-shards/${esc(c.id)}')">
            Welcome (${c.unlockShardCost} Shards)
          </button>
        </div>
      `).join('');
}

function renderHeirs(heirs) {
  document.getElementById('activeHeirsTitle').textContent = `Active Heirs (${heirs.active.length} / ${heirs.maxActive} Cradle Slots)`;
  const activeEl = document.getElementById('activeHeirsGrid');
  activeEl.innerHTML = heirs.active.length === 0
    ? '<div style="color:#e2cfb6;font-size:13px">No active heirs yet. Hold a Random Summon in the Inner Pavilion!</div>'
    : heirs.active.map(h => {
        const pct = Math.min(100, (h.currentXp / h.requiredXp) * 100);
        return `
          <div class="parchment-card">
            <div class="card-top">
              <div class="portrait-box">${PalaceArt.heirPortrait(false)}</div>
              <div>
                <div class="card-name">${esc(h.name)}</div>
                <div class="card-sub">Mother: ${esc(h.motherName)}</div>
              </div>
            </div>
            <div class="kv-line"><span>Growth XP</span><strong>${h.currentXp} / ${h.requiredXp}</strong></div>
            <div class="bar-track"><div class="bar-fill jade" style="width:${pct}%"></div></div>
            <div class="kv-line"><span>Timer</span><strong>${h.isReady ? 'READY TO NURTURE' : fmtSec(h.cooldownRemaining)}</strong></div>
            <button class="btn-imperial btn-jade" ${h.isReady ? '' : 'disabled'} onclick="postAction('/api/heirs/nurture/${esc(h.id)}')">
              Nurture Heir
            </button>
          </div>
        `;
      }).join('');

  document.getElementById('adultHeirsTitle').textContent = `Graduated Noble Heirs (${heirs.adult.length})`;
  const adultEl = document.getElementById('adultHeirsGrid');
  adultEl.innerHTML = heirs.adult.length === 0
    ? '<div style="color:#e2cfb6;font-size:13px">No graduated heirs yet.</div>'
    : heirs.adult.map(h => `
        <div class="parchment-card">
          <div class="card-top">
            <div class="portrait-box">${PalaceArt.heirPortrait(true)}</div>
            <div>
              <div class="card-name">${esc(h.name)}</div>
              <div class="card-sub">Mother: ${esc(h.motherName)}</div>
              <div style="font-size:12px;color:#1f7a6e;font-weight:700;margin-top:4px">+${esc(h.bonusPerAttr)} All Attrs (+${esc(h.totalBonus)} Power)</div>
            </div>
          </div>
        </div>
      `).join('');
}

function renderAcademy(academy, ownedRetainers) {
  document.getElementById('academyHint').textContent =
    `Training takes ${fmtSec(academy.durationSeconds)} and awards +${academy.rewardSkillXp} SkillXP & +${academy.rewardAptitudeXp} AptitudeXP.`;

  if (document.activeElement && document.activeElement.id && document.activeElement.id.startsWith('academy-select-')) {
    return;
  }

  const prev = {};
  academy.slots.forEach(s => {
    const sel = document.getElementById(`academy-select-${s.slotIndex}`);
    if (sel) prev[s.slotIndex] = sel.value;
  });

  const free = ownedRetainers.filter(r => !r.inAcademy);
  const opts = free.map(r => `<option value="${esc(r.id)}">${esc(r.name)} (Lv.${r.level}, Apt.${r.aptitude})</option>`).join('');

  document.getElementById('academyGrid').innerHTML = academy.slots.map(s => {
    if (s.isOccupied) {
      return `
        <div class="parchment-card">
          <div class="card-top">
            <div class="portrait-box">${PalaceArt.retainerPortrait(s.retainerId, '', false)}</div>
            <div>
              <div class="card-name">Study Hall #${s.slotIndex + 1}</div>
              <div class="card-sub">Scholar: <strong>${esc(s.retainerName)}</strong></div>
            </div>
          </div>
          <div class="kv-line"><span>Status</span><strong>${s.isComplete ? 'COMPLETED!' : fmtSec(s.remainingSeconds)}</strong></div>
          <div class="kv-line"><span>Rewards</span><strong>+${s.rewardSkillXp} SkillXP · +${s.rewardAptitudeXp} AptXP</strong></div>
          <button class="btn-imperial btn-gold" ${s.isComplete ? '' : 'disabled'} onclick="postAction('/api/academy/collect')">
            ${s.isComplete ? 'Collect Training Rewards' : 'Studying... (Use +3h to finish)'}
          </button>
        </div>
      `;
    }

    return `
      <div class="parchment-card">
        <div class="card-name">Study Hall #${s.slotIndex + 1} — Open Seat</div>
        <select id="academy-select-${s.slotIndex}">
          ${opts || '<option value="">No free retainers</option>'}
        </select>
        <button class="btn-imperial btn-jade" ${free.length === 0 ? 'disabled' : ''} onclick="assignAcademySlot(${s.slotIndex})">
          Begin Training
        </button>
      </div>
    `;
  }).join('');

  academy.slots.forEach(s => {
    const sel = document.getElementById(`academy-select-${s.slotIndex}`);
    if (sel && prev[s.slotIndex] && free.some(r => r.id === prev[s.slotIndex])) {
      sel.value = prev[s.slotIndex];
    }
  });
}

function renderGacha(gacha) {
  if (!gacha) return;
  document.getElementById('gachaBannersGrid').innerHTML = gacha.banners.map(b => {
    const urPct = b.urHardPity > 0 ? Math.min(100, (b.pullsSinceLastUR / b.urHardPity) * 100) : 0;
    const featuredHtml = (b.featured && b.featured.length)
      ? `<div class="banner-featured-strip">
          ${b.featured.map(f => `
            <div style="display:flex;align-items:center;gap:8px;flex:1">
              <div style="width:46px;height:46px;border-radius:8px;overflow:hidden;border:1.5px solid #ffe082">
                ${f.rewardType === 'Retainer' ? PalaceArt.retainerPortrait(f.targetId, '', false) : PalaceArt.consortPortrait(f.targetId, false)}
              </div>
              <div style="font-size:12px">
                <span class="rarity-tag rarity-UR">UR RATE-UP</span>
                <div style="font-weight:700;color:#ffe082">${esc(f.name)}</div>
              </div>
            </div>
          `).join('')}
        </div>`
      : '';

    return `
      <div class="banner-card">
        <div style="display:flex;justify-content:space-between;align-items:flex-start;gap:8px">
          <div>
            <h3 style="margin:0;color:#ffe082;font-size:18px">${esc(b.name)}</h3>
            <p style="margin:4px 0 0 0;font-size:12px;color:#e2cfb6">${esc(b.description)}</p>
          </div>
          <span class="rarity-tag rarity-UR">UR ${b.effectiveUrRatePct}%</span>
        </div>
        ${featuredHtml}
        <div style="font-size:12px;color:#e6d5b8">
          Rates: <strong>UR ${b.urRatePct}%</strong> · SSR ${b.ssrRatePct}% · SR ${b.srRatePct}% · Rare ${b.rareRatePct}% · Common ${b.commonRatePct}%
          ${b.guaranteedFeaturedUR ? ' · <strong style="color:#ffe082">★ NEXT UR 100% FEATURED!</strong>' : ''}
        </div>
        <div>
          <div class="kv-line" style="font-size:12px">
            <span>UR Pity: <strong>${b.pullsSinceLastUR} / ${b.urHardPity}</strong> (Soft @ ${b.urSoftPityStart})</span>
            <span>SSR Pity: <strong>${b.pullsSinceLastSSR} / ${b.ssrHardPity}</strong></span>
          </div>
          <div class="bar-track" style="margin-top:4px;background:rgba(255,255,255,0.14)">
            <div class="bar-fill" style="width:${urPct}%"></div>
          </div>
        </div>
        <div class="kv-line" style="font-size:12.5px;background:rgba(0,0,0,0.28);padding:8px 10px;border-radius:8px;flex-wrap:wrap;gap:6px">
          <span style="white-space:nowrap">🎫 ${esc(b.ticketDisplayName)}: <strong style="color:#ffe082">${b.ownedTickets}</strong></span>
          <span style="white-space:nowrap">💎 Gems: <strong>${esc(b.gemCostPerPull)}</strong> (10x: <strong>${esc(b.tenPullGemCost)}</strong>)</span>
        </div>
        <div class="room-actions">
          <button class="btn-imperial btn-jade" ${b.freePullAvailable ? '' : 'disabled'} onclick="postAction('/api/gacha/pull', { bannerId: '${esc(b.id)}', count: 1, paymentMode: 'FreePull' })">
            ${b.freePullAvailable ? '🎁 Daily Free' : 'Free: ' + fmtSec(b.freePullCooldownSec)}
          </button>
          <button class="btn-imperial btn-gold" style="flex:1" onclick="postAction('/api/gacha/pull', { bannerId: '${esc(b.id)}', count: 1, paymentMode: 'AutoTicketsFirst' })">
            Summon 1x
          </button>
          <button class="btn-imperial btn-crimson" style="flex:1" onclick="postAction('/api/gacha/pull', { bannerId: '${esc(b.id)}', count: 10, paymentMode: 'AutoTicketsFirst' })">
            ${b.tenPullBonusPulls > 0 ? `Summon 10+${b.tenPullBonusPulls}` : 'Summon 10x'}
          </button>
        </div>
      </div>
    `;
  }).join('');
}

function renderGachaRevealModal(g) {
  const card = document.getElementById('dramaCard');
  card.classList.add('wide');
  const costText = g.wasFreePull
    ? 'Daily Free Summon'
    : `Spent ${g.ticketsSpent} Ticket(s) & ${esc(g.gemsSpent)} Gems · Total ${g.pullCount} Summons` + (g.bonusPullCount > 0 ? ` (includes +${g.bonusPullCount} Bonus!)` : '');

  const tiles = g.results.map(r => {
    let art = '';
    if (r.rewardType === 'Retainer') art = PalaceArt.retainerPortrait(r.targetId, '', false);
    else if (r.rewardType === 'Consort') art = PalaceArt.consortPortrait(r.targetId, false);
    else if (r.rewardType === 'Shards') {
      art = r.targetId.startsWith('consort') ? PalaceArt.consortPortrait(r.targetId, false) : PalaceArt.retainerPortrait(r.targetId, '', false);
    } else if (r.currencyAwarded) {
      art = `<div style="width:44px;height:44px;margin:10px auto">${PalaceArt.icon(r.currencyAwarded)}</div>`;
    }

    const status = r.isNew
      ? '<span style="color:#1f7a6e;font-weight:800">★ NEW!</span>'
      : (r.isDuplicate
        ? `<span style="color:#9b1c24;font-weight:700">DUPE +${r.shardsAwarded} Shards</span>`
        : (r.rewardType === 'Shards' ? `<span style="color:#6b46c1;font-weight:700">+${r.shardsAwarded} Shards</span>` : 'Supply'));

    return `
      <div class="reveal-tile tile-${esc(r.rarity)}">
        <div style="margin-bottom:4px">
          <span class="rarity-tag rarity-${esc(r.rarity)}">${esc(r.rarity)}</span>
          ${r.isBonusPull ? '<span class="rarity-tag" style="background:#1f7a6e;margin-left:2px">+1 BONUS</span>' : ''}
        </div>
        <div style="width:64px;height:64px;margin:0 auto 5px auto;border-radius:8px;overflow:hidden">${art}</div>
        <div style="font-weight:700;line-height:1.2">${esc(r.displayName)}</div>
        <div style="margin-top:3px;font-size:10.5px">${status}</div>
      </div>
    `;
  }).join('');

  showDramaModal(`
    <h2 style="margin:0 0 4px 0;color:#6b1d45">🌟 ${esc(g.bannerName)}</h2>
    <div style="font-size:12px;color:#6b5344">${costText}</div>
    <div class="reveal-grid">${tiles}</div>
    <button class="btn-imperial btn-gold" onclick="closeDramaModal()">Claim Summons</button>
  `);
}

function renderChronicle(events) {
  document.getElementById('eventLog').innerHTML = events.map(e => `
    <div class="chron-item ${esc(e.kind)}">
      <div style="display:flex;justify-content:space-between;font-size:10px;color:#d6c3a5;margin-bottom:2px">
        <strong>${esc(e.eventName)}</strong><span>${esc(e.timeLabel)}</span>
      </div>
      <div>${esc(e.message)}</div>
    </div>
  `).join('');
}

function renderBattleModal(b) {
  const title = b.victory ? `🏆 VICTORY — Stage ${b.stageId}` : `⚔ REPULSED — Stage ${b.stageId}`;
  const color = b.victory ? '#1f7a6e' : '#9b1c24';
  showDramaModal(`
    <div style="width:96px;height:96px;margin:0 auto 10px auto;border:2px solid #9c6b16;border-radius:10px;overflow:hidden">
      ${PalaceArt.bossPortrait(b.stageId)}
    </div>
    <h2 style="margin:0 0 6px 0;color:${color}">${title}</h2>
    <div style="font-weight:700;margin-bottom:10px">${esc(b.stageName)}</div>
    <div style="font-size:13px;background:rgba(156,107,22,0.1);padding:10px;border-radius:8px;margin-bottom:12px">
      Enemy HP: <strong>${esc(b.enemyHp)}</strong> ÷ Your Force <strong>${esc(b.playerForce)}</strong><br/>
      Soldiers Required: <strong>${esc(b.requiredSoldiers)}</strong> · Soldiers Lost: <strong>${esc(b.soldiersLost)}</strong>
    </div>
    ${b.victory ? `
      <div style="font-size:13px;margin-bottom:14px">
        <strong>Spoils of War:</strong><br/>
        +${esc(b.rewardSilver)} Silver · +${esc(b.rewardGrain)} Grain · +${esc(b.rewardPrestige)} Prestige · +${esc(b.rewardGems)} Gems
        ${b.unlockedRetainerName ? `<div style="margin-top:6px;color:#9b1c24;font-weight:700">🎉 Recruited Retainer: ${esc(b.unlockedRetainerName)}!</div>` : ''}
      </div>
    ` : `<p style="color:#9b1c24;font-size:13px">${esc(b.failureReason)}</p>`}
    <button class="btn-imperial btn-gold" onclick="closeDramaModal()">Continue</button>
  `);
}

function renderEncounterModal(enc) {
  const portrait = enc.consortId
    ? `<div style="width:96px;height:96px;margin:0 auto 10px auto;border:2px solid #9c6b16;border-radius:10px;overflow:hidden">${PalaceArt.consortPortrait(enc.consortId, false)}</div>`
    : (enc.currency ? `<div style="width:64px;height:64px;margin:0 auto 10px auto">${PalaceArt.icon(enc.currency)}</div>` : '');

  let body = '';
  if (enc.kind === 'visit') {
    if (enc.consortUnlocked) {
      body = `<p style="color:#9b1c24;font-weight:700">✨ ${esc(enc.consortName)} joined the Inner Pavilion!</p>`;
    } else if (enc.shardsGained > 0) {
      body = `<p><strong>${esc(enc.consortName)}</strong> gifted you <strong>+${enc.shardsGained} Keepsake Shards</strong>!</p>`;
    } else if (enc.consortName) {
      body = `<p><strong>${esc(enc.consortName)}</strong> gained +${enc.intimacyGained} Intimacy &amp; +${enc.charmGained} Charm.</p>`;
    } else if (enc.currency) {
      body = `<p>Received <strong>+${esc(enc.currencyAmount)} ${esc(enc.currency)}</strong>!</p>`;
    }
  } else {
    body = `<p><strong>${esc(enc.consortName)}</strong> gained <strong>+${enc.intimacyXpGained} Intimacy XP</strong>${enc.intimacyLevelsGained > 0 ? ` (+${enc.intimacyLevelsGained} Intimacy Level!)` : ''}.</p>`
      + (enc.heirBorn ? `<div style="background:#ebfbee;border:1.5px solid #2f855a;border-radius:8px;padding:8px;margin-bottom:10px;color:#22543d;font-weight:700">👶 Joyous News! ${esc(enc.heirName)} has been born!</div>` : '');
  }

  showDramaModal(`
    ${portrait}
    <h2 style="margin:0 0 6px 0;color:#6b1d45">${esc(enc.title)}</h2>
    ${body}
    <button class="btn-imperial btn-gold" onclick="closeDramaModal()">Splendid</button>
  `);
}

function renderOfflineModal(r) {
  showDramaModal(`
    <h2 style="margin:0 0 6px 0;color:#9c6b16">🌅 Welcome Back, My Lord</h2>
    <p style="margin:0 0 12px 0;font-size:13px">During your absence of <strong>${esc(r.duration)}</strong>, the imperial court continued its duties:</p>
    <div style="background:rgba(156,107,22,0.12);border-radius:8px;padding:12px;font-size:14px;margin-bottom:14px;text-align:left">
      <div>• Accrued Silver: <strong>+${esc(r.silver)}</strong></div>
      <div>• Accrued Grain: <strong>+${esc(r.grain)}</strong></div>
      <div>• Recruited Soldiers: <strong>+${esc(r.soldiers)}</strong></div>
      <div>• Academy Sessions Finished: <strong>${r.academyDone}</strong></div>
      <div>• Heirs Ready for Nurture: <strong>${r.readyHeirs}</strong></div>
    </div>
    <button class="btn-imperial btn-gold" onclick="closeDramaModal()">Claim &amp; Resume</button>
  `);
}

initStaticIcons();
fetchState();
setInterval(() => {
  const saveOpen = !document.getElementById('saveModal').classList.contains('hidden');
  const dramaOpen = !document.getElementById('dramaModal').classList.contains('hidden');
  if (!saveOpen && !dramaOpen) {
    fetchState().catch(() => {});
  }
}, 2500);
