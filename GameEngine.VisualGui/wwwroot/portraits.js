// Self-contained SVG graphics & portrait renderer for PalaceSimEngine Visual GUI
window.PalaceArt = (function () {
  const ICONS = {
    Silver: `<svg viewBox="0 0 32 32" class="icon-svg"><ellipse cx="16" cy="21" rx="12" ry="6" fill="#d9e2ec" stroke="#829ab1" stroke-width="1.5"/><path d="M7 18 Q16 25 25 18 L23 13 Q16 17 9 13 Z" fill="#f0f4f8" stroke="#829ab1" stroke-width="1.4"/><ellipse cx="16" cy="13" rx="6" ry="3.2" fill="#ffffff" stroke="#9fb3c8" stroke-width="1.2"/></svg>`,
    Grain: `<svg viewBox="0 0 32 32" class="icon-svg"><path d="M16 28 L16 7" stroke="#b7791f" stroke-width="2.2" stroke-linecap="round"/><ellipse cx="12" cy="11" rx="3.2" ry="2" transform="rotate(-35 12 11)" fill="#f6c945" stroke="#b7791f"/><ellipse cx="20" cy="11" rx="3.2" ry="2" transform="rotate(35 20 11)" fill="#f6c945" stroke="#b7791f"/><ellipse cx="11.5" cy="16" rx="3.6" ry="2.2" transform="rotate(-35 11.5 16)" fill="#f6c945" stroke="#b7791f"/><ellipse cx="20.5" cy="16" rx="3.6" ry="2.2" transform="rotate(35 20.5 16)" fill="#f6c945" stroke="#b7791f"/><ellipse cx="12" cy="21" rx="3.4" ry="2" transform="rotate(-30 12 21)" fill="#ecc94b" stroke="#b7791f"/><ellipse cx="20" cy="21" rx="3.4" ry="2" transform="rotate(30 20 21)" fill="#ecc94b" stroke="#b7791f"/></svg>`,
    Soldiers: `<svg viewBox="0 0 32 32" class="icon-svg"><path d="M16 5 L24 9 V17 C24 22.5 20.5 26.2 16 28 C11.5 26.2 8 22.5 8 17 V9 Z" fill="#c53030" stroke="#f6ad55" stroke-width="1.8"/><path d="M16 9 L16 24 M11 15 L21 15" stroke="#fbd38d" stroke-width="2.2" stroke-linecap="round"/></svg>`,
    Gems: `<svg viewBox="0 0 32 32" class="icon-svg"><polygon points="10,6 22,6 28,13 16,27 4,13" fill="#38b2ac" stroke="#b2f5ea" stroke-width="1.6"/><polygon points="10,6 16,13 4,13" fill="#81e6d9" opacity="0.75"/><polygon points="22,6 28,13 16,13" fill="#2c7a7b" opacity="0.65"/><polygon points="10,6 22,6 16,13" fill="#e6fffa" opacity="0.7"/></svg>`,
    Power: `<svg viewBox="0 0 32 32" class="icon-svg"><path d="M17 4 C20 10 25 12 24 19 C23.5 24 20 27 16 27 C11 27 8 23.5 8.5 18.5 C9 14 12 12 13 9 C14 12 15.5 12.5 15.5 12.5 C15 9 15.5 6.5 17 4 Z" fill="#f6ad55" stroke="#dd6b20" stroke-width="1.5"/><path d="M16 14 C18.5 17 19.5 20 18.5 22.5 C17.8 24 16.5 24.5 15.5 24.5 C13.5 24.5 12.5 22.8 13 20.5 C13.5 18 15 16.5 16 14 Z" fill="#fefcbf"/></svg>`
  };

  function icon(name) {
    return ICONS[name] || '';
  }

  function lordPortrait(rank) {
    const r = Math.max(1, Math.min(6, rank || 1));
    const robeColors = ['#2d4a6f', '#2b6cb0', '#2f6f4e', '#6b2d5c', '#9b2226', '#b8860b'];
    const trimColors = ['#cbd5e0', '#90cdf4', '#9ae6b4', '#e9d8fd', '#f6ad55', '#fff3b0'];
    const bgColors = ['#1b263b', '#1d3557', '#1b4332', '#3c1642', '#4a0e17', '#5c3d00'];
    const robe = robeColors[r - 1];
    const trim = trimColors[r - 1];
    const bg = bgColors[r - 1];

    const crown = r >= 5
      ? `<rect x="26" y="13" width="48" height="7" rx="2" fill="#f6c945" stroke="#8a5a00" stroke-width="1.5"/>
         <line x1="30" y1="20" x2="30" y2="29" stroke="#f6c945" stroke-width="1.4"/>
         <line x1="40" y1="20" x2="40" y2="29" stroke="#f6c945" stroke-width="1.4"/>
         <line x1="60" y1="20" x2="60" y2="29" stroke="#f6c945" stroke-width="1.4"/>
         <line x1="70" y1="20" x2="70" y2="29" stroke="#f6c945" stroke-width="1.4"/>
         <circle cx="50" cy="11" r="4" fill="#e53e3e" stroke="#f6c945" stroke-width="1.4"/>`
      : `<rect x="33" y="16" width="34" height="14" rx="5" fill="#1a202c" stroke="${trim}" stroke-width="1.3"/>
         <rect x="14" y="23" width="22" height="5" rx="2.5" fill="#1a202c" stroke="${trim}" stroke-width="1"/>
         <rect x="64" y="23" width="22" height="5" rx="2.5" fill="#1a202c" stroke="${trim}" stroke-width="1"/>
         <circle cx="50" cy="23" r="3" fill="${trim}"/>`;

    return `<svg viewBox="0 0 100 100" class="portrait-svg">
      <defs><radialGradient id="lg${r}" cx="50%" cy="35%" r="65%"><stop offset="0%" stop-color="${trim}" stop-opacity="0.35"/><stop offset="100%" stop-color="${bg}"/></radialGradient></defs>
      <rect width="100" height="100" rx="10" fill="url(#lg${r})"/>
      <circle cx="50" cy="48" r="38" fill="none" stroke="${trim}" stroke-opacity="0.25" stroke-width="1.5" stroke-dasharray="4 3"/>
      <path d="M18 100 C20 74 34 68 50 68 C66 68 80 74 82 100 Z" fill="${robe}" stroke="${trim}" stroke-width="2"/>
      <path d="M40 68 L50 86 L60 68" fill="none" stroke="${trim}" stroke-width="2.5"/>
      <rect x="44" y="57" width="12" height="12" rx="4" fill="#f4c7a1"/>
      <ellipse cx="50" cy="45" rx="16" ry="18" fill="#fbd8b8" stroke="#c7956d" stroke-width="1.2"/>
      <circle cx="44" cy="44" r="2" fill="#1f2328"/><circle cx="56" cy="44" r="2" fill="#1f2328"/>
      <path d="M40 39 Q44 37 47 39 M53 39 Q56 37 60 39" stroke="#2d3748" stroke-width="1.4" fill="none"/>
      <path d="M45 53 Q50 56 55 53" stroke="#9b5b3c" stroke-width="1.5" fill="none" stroke-linecap="round"/>
      ${r >= 3 ? `<path d="M42 52 Q50 58 58 52" stroke="#2d3748" stroke-width="1.4" fill="none"/>` : ''}
      ${crown}
    </svg>`;
  }

  const RETAINER_STYLES = {
    retainer_c_01: { bg: '#2f353b', robe: '#59656f', trim: '#cbd5e0', hat: 'helm', badge: '⚔' },
    retainer_c_02: { bg: '#2c3639', robe: '#4f5d5e', trim: '#cbd5e0', hat: 'official', badge: '⚖' },
    retainer_c_03: { bg: '#273043', robe: '#4a5870', trim: '#cbd5e0', hat: 'scholar', badge: '📜' },
    retainer_c_04: { bg: '#332c3b', robe: '#5d506b', trim: '#cbd5e0', hat: 'plume', badge: '🪭' },
    retainer_r_01: { bg: '#1e3547', robe: '#2b6cb0', trim: '#90cdf4', hat: 'helm', badge: '⚔' },
    retainer_r_02: { bg: '#163b36', robe: '#2c7a7b', trim: '#81e6d9', hat: 'official', badge: '⚖' },
    retainer_r_03: { bg: '#1b2e4a', robe: '#3182ce', trim: '#bee3f8', hat: 'scholar', badge: '📜' },
    retainer_r_04: { bg: '#243b4a', robe: '#319795', trim: '#b2f5ea', hat: 'plume', badge: '🪭' },
    retainer_01: { bg: '#4a1515', robe: '#9b2c2c', trim: '#f6ad55', hat: 'helm', badge: '⚔' },
    retainer_02: { bg: '#183a37', robe: '#2c7a7b', trim: '#e2e8f0', hat: 'official', badge: '⚖' },
    retainer_03: { bg: '#1a2a4a', robe: '#2b6cb0', trim: '#90cdf4', hat: 'scholar', badge: '📜' },
    retainer_04: { bg: '#3c1e4a', robe: '#6b46c1', trim: '#fbb6ce', hat: 'plume', badge: '🪭' },
    retainer_05: { bg: '#4a1d0b', robe: '#c05621', trim: '#fbd38d', hat: 'marshal', badge: '🛡' },
    retainer_06: { bg: '#423108', robe: '#b7791f', trim: '#fefcbf', hat: 'chancellor', badge: '👑' },
    retainer_ssr_01: { bg: '#161b33', robe: '#3b429f', trim: '#a3bffa', hat: 'scholar', badge: '🌙' },
    retainer_ssr_02: { bg: '#1b3a2b', robe: '#276749', trim: '#f6e05e', hat: 'official', badge: '💰' },
    retainer_ur_01: { bg: '#3b0d11', robe: '#9b1c24', trim: '#ffe082', hat: 'ur_warlord', badge: '🐉' },
    retainer_ur_02: { bg: '#1e113a', robe: '#553c9a', trim: '#ffe082', hat: 'ur_sage', badge: '🌟' }
  };

  function retainerPortrait(id, specialty, locked) {
    const st = RETAINER_STYLES[id] || {
      bg: '#2d3748', robe: '#4a5568', trim: '#cbd5e0', hat: 'official', badge: '★'
    };
    let headGear = '';
    if (st.hat === 'helm' || st.hat === 'marshal') {
      headGear = `<path d="M32 36 C32 18 68 18 68 36 Z" fill="#4a5568" stroke="${st.trim}" stroke-width="2"/>
                  <path d="M46 16 L50 6 L54 16 Z" fill="#e53e3e"/>
                  <rect x="31" y="32" width="38" height="5" rx="2" fill="${st.trim}"/>`;
    } else if (st.hat === 'scholar') {
      headGear = `<path d="M34 32 L38 17 L62 17 L66 32 Z" fill="#1a365d" stroke="${st.trim}" stroke-width="1.5"/>
                  <circle cx="50" cy="24" r="3.5" fill="${st.trim}"/>`;
    } else if (st.hat === 'plume') {
      headGear = `<rect x="35" y="19" width="30" height="13" rx="6" fill="#322659" stroke="${st.trim}" stroke-width="1.5"/>
                  <path d="M62 22 Q78 12 75 28" fill="none" stroke="${st.trim}" stroke-width="2.5" stroke-linecap="round"/>`;
    } else if (st.hat === 'chancellor') {
      headGear = `<rect x="31" y="15" width="38" height="15" rx="4" fill="#1a202c" stroke="${st.trim}" stroke-width="2"/>
                  <rect x="13" y="21" width="18" height="5" rx="2" fill="${st.trim}"/>
                  <rect x="69" y="21" width="18" height="5" rx="2" fill="${st.trim}"/>
                  <polygon points="50,12 54,19 46,19" fill="${st.trim}"/>`;
    } else if (st.hat === 'ur_warlord') {
      headGear = `<circle cx="50" cy="44" r="34" fill="none" stroke="#ffe082" stroke-width="2" stroke-dasharray="6 4" opacity="0.75"/>
                  <path d="M30 35 C30 15 70 15 70 35 Z" fill="#2d0a0e" stroke="#ffe082" stroke-width="2.2"/>
                  <path d="M22 20 Q36 28 38 33 M78 20 Q64 28 62 33" fill="none" stroke="#ffe082" stroke-width="3" stroke-linecap="round"/>
                  <polygon points="50,6 55,19 45,19" fill="#f6c945"/>`;
    } else if (st.hat === 'ur_sage') {
      headGear = `<circle cx="50" cy="44" r="35" fill="none" stroke="#ffe082" stroke-width="2" stroke-dasharray="5 3" opacity="0.75"/>
                  <path d="M32 32 L38 12 L50 18 L62 12 L68 32 Z" fill="#2b175c" stroke="#ffe082" stroke-width="2"/>
                  <circle cx="50" cy="14" r="4" fill="#ffe082"/>`;
    } else {
      headGear = `<rect x="34" y="18" width="32" height="13" rx="4" fill="#1a202c" stroke="${st.trim}" stroke-width="1.5"/>
                  <rect x="16" y="23" width="18" height="4" rx="2" fill="#1a202c" stroke="${st.trim}" stroke-width="1"/>
                  <rect x="66" y="23" width="18" height="4" rx="2" fill="#1a202c" stroke="${st.trim}" stroke-width="1"/>`;
    }

    const filter = locked ? 'filter="grayscale(1) brightness(0.55)"' : '';
    return `<svg viewBox="0 0 100 100" class="portrait-svg" ${filter}>
      <rect width="100" height="100" rx="10" fill="${st.bg}"/>
      <circle cx="50" cy="48" r="40" fill="${st.trim}" opacity="0.09"/>
      <path d="M16 100 C18 72 34 67 50 67 C66 67 82 72 84 100 Z" fill="${st.robe}" stroke="${st.trim}" stroke-width="2"/>
      <path d="M38 68 L50 88 L62 68" fill="none" stroke="${st.trim}" stroke-width="2.5"/>
      <rect x="44" y="57" width="12" height="12" rx="4" fill="#f3c6a5"/>
      <ellipse cx="50" cy="45" rx="15" ry="17" fill="#fbe0c6" stroke="#c7956d" stroke-width="1.2"/>
      <circle cx="44" cy="44" r="2" fill="#1a202c"/><circle cx="56" cy="44" r="2" fill="#1a202c"/>
      <path d="M40 39 L47 40 M53 40 L60 39" stroke="#2d3748" stroke-width="1.6" stroke-linecap="round"/>
      <path d="M45 53 Q50 55 55 53" stroke="#8c4a2f" stroke-width="1.4" fill="none"/>
      ${headGear}
      <circle cx="82" cy="82" r="13" fill="#1a202c" fill-opacity="0.82" stroke="${st.trim}" stroke-width="1.5"/>
      <text x="82" y="86.5" text-anchor="middle" font-size="13" fill="#fff">${st.badge}</text>
    </svg>`;
  }

  const CONSORT_STYLES = {
    consort_c_01: { bg: '#352f36', silk: '#718096', accent: '#e2e8f0', pin: '#cbd5e0' },
    consort_c_02: { bg: '#2f3636', silk: '#687676', accent: '#e2e8f0', pin: '#cbd5e0' },
    consort_c_03: { bg: '#38302e', silk: '#8a7268', accent: '#edf2f7', pin: '#cbd5e0' },
    consort_r_01: { bg: '#1a365d', silk: '#3182ce', accent: '#bee3f8', pin: '#90cdf4' },
    consort_r_02: { bg: '#1d4044', silk: '#319795', accent: '#b2f5ea', pin: '#81e6d9' },
    consort_r_03: { bg: '#1e3a4c', silk: '#2b6cb0', accent: '#90cdf4', pin: '#fbd38d' },
    consort_01: { bg: '#4a1936', silk: '#d53f8c', accent: '#fed7e2', pin: '#f6c945' },
    consort_02: { bg: '#143d3d', silk: '#2c7a7b', accent: '#b2f5ea', pin: '#fbd38d' },
    consort_03: { bg: '#4a2511', silk: '#dd6b20', accent: '#feebc8', pin: '#f6c945' },
    consort_04: { bg: '#32194a', silk: '#805ad5', accent: '#e9d8fd', pin: '#f6e05e' },
    consort_ssr_01: { bg: '#162447', silk: '#3182ce', accent: '#bee3f8', pin: '#f6e05e' },
    consort_ssr_02: { bg: '#133b2e', silk: '#2f855a', accent: '#c6f6d5', pin: '#f6c945' },
    consort_ur_01: { bg: '#4a0e1f', silk: '#e53e3e', accent: '#ffe082', pin: '#ffe082', mythic: true },
    consort_ur_02: { bg: '#211047', silk: '#9f7aea', accent: '#ffe082', pin: '#ffe082', mythic: true }
  };

  function consortPortrait(id, locked) {
    const st = CONSORT_STYLES[id] || { bg: '#4a1936', silk: '#b83280', accent: '#fed7e2', pin: '#f6c945' };
    const filter = locked ? 'filter="grayscale(1) brightness(0.55)"' : '';
    const halo = st.mythic ? `<circle cx="50" cy="44" r="38" fill="none" stroke="#ffe082" stroke-width="2" stroke-dasharray="5 3" opacity="0.8"/>` : '';
    return `<svg viewBox="0 0 100 100" class="portrait-svg" ${filter}>
      <rect width="100" height="100" rx="10" fill="${st.bg}"/>
      ${halo}
      <circle cx="50" cy="44" r="36" fill="${st.accent}" opacity="0.12"/>
      <!-- Hair back -->
      <ellipse cx="50" cy="39" rx="22" ry="22" fill="#1a1625"/>
      <circle cx="34" cy="24" r="8" fill="#1a1625"/>
      <circle cx="66" cy="24" r="8" fill="#1a1625"/>
      <!-- Hairpins & blossom -->
      <line x1="20" y1="22" x2="80" y2="22" stroke="${st.pin}" stroke-width="2.2" stroke-linecap="round"/>
      <circle cx="22" cy="22" r="3.2" fill="${st.accent}" stroke="${st.pin}"/>
      <circle cx="78" cy="22" r="3.2" fill="${st.accent}" stroke="${st.pin}"/>
      <circle cx="50" cy="20" r="4.5" fill="${st.silk}" stroke="${st.pin}" stroke-width="1.3"/>
      <!-- Silk robe -->
      <path d="M18 100 C20 74 34 68 50 68 C66 68 80 74 82 100 Z" fill="${st.silk}" stroke="${st.accent}" stroke-width="2"/>
      <path d="M36 70 Q50 86 64 70" fill="none" stroke="${st.accent}" stroke-width="2.5"/>
      <!-- Face -->
      <rect x="45" y="57" width="10" height="12" rx="4" fill="#fde3d2"/>
      <ellipse cx="50" cy="46" rx="14.5" ry="16" fill="#ffeadb" stroke="#dba68b" stroke-width="1"/>
      <path d="M36 39 Q50 32 64 39" fill="#1a1625"/>
      <circle cx="44" cy="46" r="2" fill="#23192d"/><circle cx="56" cy="46" r="2" fill="#23192d"/>
      <ellipse cx="40.5" cy="50" rx="2.6" ry="1.4" fill="#f687b3" opacity="0.55"/>
      <ellipse cx="59.5" cy="50" rx="2.6" ry="1.4" fill="#f687b3" opacity="0.55"/>
      <path d="M47 54 Q50 56.5 53 54" stroke="#c53030" stroke-width="1.6" fill="none" stroke-linecap="round"/>
    </svg>`;
  }

  function heirPortrait(isAdult) {
    if (isAdult) {
      return `<svg viewBox="0 0 100 100" class="portrait-svg">
        <rect width="100" height="100" rx="10" fill="#1f3b2e"/>
        <circle cx="50" cy="46" r="36" fill="#9ae6b4" opacity="0.14"/>
        <path d="M20 100 C22 74 35 68 50 68 C65 68 78 74 80 100 Z" fill="#2f855a" stroke="#f6e05e" stroke-width="2"/>
        <path d="M40 69 L50 85 L60 69" fill="none" stroke="#f6e05e" stroke-width="2"/>
        <ellipse cx="50" cy="45" rx="14" ry="16" fill="#ffeadb"/>
        <path d="M35 38 Q50 26 65 38" fill="#1a202c"/>
        <circle cx="50" cy="24" r="6" fill="#1a202c" stroke="#f6e05e" stroke-width="1.6"/>
        <circle cx="44" cy="45" r="2" fill="#1a202c"/><circle cx="56" cy="45" r="2" fill="#1a202c"/>
        <path d="M46 53 Q50 56 54 53" stroke="#9b5b3c" stroke-width="1.5" fill="none"/>
      </svg>`;
    }
    return `<svg viewBox="0 0 100 100" class="portrait-svg">
      <rect width="100" height="100" rx="10" fill="#44253e"/>
      <circle cx="50" cy="50" r="36" fill="#fbb6ce" opacity="0.16"/>
      <ellipse cx="50" cy="78" rx="26" ry="22" fill="#e53e3e" stroke="#fbd38d" stroke-width="2"/>
      <ellipse cx="50" cy="48" rx="16" ry="15" fill="#ffeadb"/>
      <circle cx="34" cy="38" r="5" fill="#1a202c"/><circle cx="66" cy="38" r="5" fill="#1a202c"/>
      <circle cx="44" cy="47" r="2.2" fill="#1a202c"/><circle cx="56" cy="47" r="2.2" fill="#1a202c"/>
      <ellipse cx="40" cy="51" rx="2.8" ry="1.5" fill="#f687b3" opacity="0.6"/>
      <ellipse cx="60" cy="51" rx="2.8" ry="1.5" fill="#f687b3" opacity="0.6"/>
      <path d="M47 54 Q50 57 53 54" stroke="#c53030" stroke-width="1.6" fill="none"/>
    </svg>`;
  }

  function bossPortrait(stageId) {
    const tier = Math.min(3, Math.floor((stageId - 1) / 4));
    const bg = ['#3b1818', '#3c1e3b', '#422006', '#2b0a0a'][tier];
    const armor = ['#742a2a', '#553c9a', '#975a16', '#9b2c2c'][tier];
    const trim = ['#f6ad55', '#d6bcfa', '#fefcbf', '#fc8181'][tier];
    return `<svg viewBox="0 0 120 120" class="portrait-svg">
      <rect width="120" height="120" rx="12" fill="${bg}"/>
      <polygon points="60,8 110,60 60,112 10,60" fill="${trim}" opacity="0.08"/>
      <path d="M22 120 C24 84 42 78 60 78 C78 78 96 84 98 120 Z" fill="${armor}" stroke="${trim}" stroke-width="2.5"/>
      <path d="M36 46 C36 22 84 22 84 46 Z" fill="#1a202c" stroke="${trim}" stroke-width="2.4"/>
      <path d="M28 32 L40 40 M92 32 L80 40" stroke="${trim}" stroke-width="4" stroke-linecap="round"/>
      <ellipse cx="60" cy="57" rx="18" ry="19" fill="#e2b494" stroke="#8a5a3a"/>
      <path d="M47 51 L55 54 M73 51 L65 54" stroke="#1a202c" stroke-width="2.6" stroke-linecap="round"/>
      <circle cx="52" cy="56" r="2.4" fill="#e53e3e"/><circle cx="68" cy="56" r="2.4" fill="#e53e3e"/>
      <path d="M52 67 Q60 63 68 67" stroke="#4a1d1d" stroke-width="2.2" fill="none"/>
    </svg>`;
  }

  function palaceMapSvg(badges) {
    const b = badges || {};
    function badgeTag(x, y, count, color) {
      if (!count || count <= 0) return '';
      return `<g class="map-badge">
        <circle cx="${x}" cy="${y}" r="14" fill="${color}" stroke="#fff3b0" stroke-width="2.2"/>
        <text x="${x}" y="${y + 4.5}" text-anchor="middle" font-size="12" font-weight="700" fill="#fff">${count > 99 ? '99+' : count}</text>
      </g>`;
    }

    return `<svg viewBox="0 0 960 520" class="palace-map-svg" xmlns="http://www.w3.org/2000/svg">
      <defs>
        <linearGradient id="skyGrad" x1="0" y1="0" x2="0" y2="1">
          <stop offset="0%" stop-color="#1a1c38"/>
          <stop offset="55%" stop-color="#3a2342"/>
          <stop offset="100%" stop-color="#7c3a44"/>
        </linearGradient>
        <linearGradient id="groundGrad" x1="0" y1="0" x2="0" y2="1">
          <stop offset="0%" stop-color="#2e3b2f"/>
          <stop offset="100%" stop-color="#1d2621"/>
        </linearGradient>
        <linearGradient id="roofGold" x1="0" y1="0" x2="0" y2="1">
          <stop offset="0%" stop-color="#f6d365"/>
          <stop offset="100%" stop-color="#b7791f"/>
        </linearGradient>
        <linearGradient id="roofRed" x1="0" y1="0" x2="0" y2="1">
          <stop offset="0%" stop-color="#c53030"/>
          <stop offset="100%" stop-color="#742a2a"/>
        </linearGradient>
        <linearGradient id="roofJade" x1="0" y1="0" x2="0" y2="1">
          <stop offset="0%" stop-color="#38b2ac"/>
          <stop offset="100%" stop-color="#1d4044"/>
        </linearGradient>
        <radialGradient id="moonGlow" cx="50%" cy="50%" r="50%">
          <stop offset="0%" stop-color="#fff9db" stop-opacity="0.95"/>
          <stop offset="45%" stop-color="#fbd38d" stop-opacity="0.4"/>
          <stop offset="100%" stop-color="#fbd38d" stop-opacity="0"/>
        </radialGradient>
      </defs>

      <!-- Sky & Distant Mountains -->
      <rect width="960" height="520" fill="url(#skyGrad)"/>
      <circle cx="805" cy="86" r="68" fill="url(#moonGlow)"/>
      <circle cx="805" cy="86" r="28" fill="#fff9db"/>
      <path d="M0 205 Q130 120 270 185 T560 175 T840 155 T960 190 L960 250 L0 250 Z" fill="#231934" opacity="0.72"/>
      <path d="M0 230 Q180 165 360 215 T740 195 T960 225 L960 270 L0 270 Z" fill="#1b1b2f" opacity="0.85"/>

      <!-- Drifting Clouds -->
      <g class="cloud-drift" opacity="0.22" fill="#fde8d7">
        <ellipse cx="160" cy="82" rx="48" ry="13"/>
        <ellipse cx="195" cy="76" rx="34" ry="11"/>
        <ellipse cx="560" cy="64" rx="54" ry="12"/>
        <ellipse cx="600" cy="59" rx="32" ry="10"/>
      </g>

      <!-- Courtyard Ground & Stone Paths -->
      <rect y="235" width="960" height="285" fill="url(#groundGrad)"/>
      <polygon points="480,240 580,520 380,520" fill="#5a534a" opacity="0.82"/>
      <line x1="480" y1="245" x2="480" y2="520" stroke="#7c7366" stroke-width="2" stroke-dasharray="10 8"/>
      <path d="M180 355 Q480 325 780 355" fill="none" stroke="#6c645a" stroke-width="22" stroke-linecap="round" opacity="0.78"/>
      <path d="M210 445 Q480 420 750 445" fill="none" stroke="#6c645a" stroke-width="18" stroke-linecap="round" opacity="0.7"/>

      <!-- Ornamental Koi Pond -->
      <ellipse cx="655" cy="400" rx="68" ry="24" fill="#1e4e5f" stroke="#718096" stroke-width="3"/>
      <ellipse cx="655" cy="398" rx="54" ry="15" fill="#2b6cb0" opacity="0.45"/>
      <circle cx="640" cy="398" r="4" fill="#f6ad55"/>
      <circle cx="672" cy="403" r="3.5" fill="#fc8181"/>

      <!-- 7. CELESTIAL SUMMON ALTAR (GACHA) - Upper-Right Moonlit Terrace -->
      <g class="map-building" role="button" tabindex="0" aria-label="Summon Altar" onclick="openRoom('gacha')">
        <ellipse cx="786" cy="176" rx="76" ry="14" fill="#000" opacity="0.28"/>
        <circle cx="786" cy="138" r="36" fill="none" stroke="#ffe082" stroke-width="1.8" stroke-dasharray="5 3" opacity="0.72"/>
        <polygon points="734,174 838,174 826,158 746,158" fill="#4a2561" stroke="#ffe082" stroke-width="1.8"/>
        <rect x="760" y="128" width="52" height="30" fill="#2d1440" stroke="#ffe082" stroke-width="1.6"/>
        <path d="M736 130 Q786 106 836 130 L816 104 Q786 92 756 104 Z" fill="url(#roofGold)" stroke="#744210" stroke-width="1.8"/>
        <circle cx="786" cy="143" r="8" fill="#ffe082" class="lantern-glow"/>
        <rect x="720" y="176" width="132" height="23" rx="11.5" fill="#2d1440" fill-opacity="0.94" stroke="#ffe082" stroke-width="1.5"/>
        <text x="786" y="191.5" text-anchor="middle" font-size="11.5" font-weight="700" fill="#ffe082">🌟 Summon Altar</text>
        ${badgeTag(842, 108, b.gacha, '#805ad5')}
      </g>

      <!-- 1. GRAND AUDIENCE HALL (COURT LEVIES) - Center Imperial Throne -->
      <g class="map-building" role="button" tabindex="0" aria-label="Court Levies" onclick="openRoom('levies')">
        <ellipse cx="480" cy="276" rx="125" ry="22" fill="#000" opacity="0.32"/>
        <rect x="380" y="202" width="200" height="68" fill="#8b1e24" stroke="#f6c945" stroke-width="2"/>
        <rect x="454" y="224" width="52" height="46" fill="#2b1214" stroke="#f6c945" stroke-width="2"/>
        <line x1="406" y1="202" x2="406" y2="270" stroke="#f6c945" stroke-width="4"/>
        <line x1="432" y1="202" x2="432" y2="270" stroke="#f6c945" stroke-width="4"/>
        <line x1="528" y1="202" x2="528" y2="270" stroke="#f6c945" stroke-width="4"/>
        <line x1="554" y1="202" x2="554" y2="270" stroke="#f6c945" stroke-width="4"/>
        <!-- Double Imperial Curved Roof -->
        <path d="M342 206 Q480 177 618 206 L594 172 Q480 156 366 172 Z" fill="url(#roofGold)" stroke="#744210" stroke-width="2"/>
        <path d="M382 170 Q480 136 578 170 L545 130 Q480 112 415 130 Z" fill="url(#roofGold)" stroke="#744210" stroke-width="2"/>
        <rect x="444" y="179" width="72" height="20" rx="3" fill="#1a1210" stroke="#f6c945" stroke-width="1.6"/>
        <text x="480" y="193" text-anchor="middle" font-size="11" font-weight="700" fill="#fbd38d">AUDIENCE</text>
        <rect x="405" y="274" width="150" height="24" rx="12" fill="#1b1414" fill-opacity="0.92" stroke="#f6c945" stroke-width="1.4"/>
        <text x="480" y="290" text-anchor="middle" font-size="12" font-weight="700" fill="#fefcbf">Court Levies</text>
        ${badgeTag(594, 166, b.levies, '#e53e3e')}
      </g>

      <!-- 2. HALL OF RETAINERS - Upper-Left Courtyard -->
      <g class="map-building" role="button" tabindex="0" aria-label="Retainers Hall" onclick="openRoom('retainers')">
        <ellipse cx="174" cy="316" rx="95" ry="16" fill="#000" opacity="0.32"/>
        <rect x="104" y="256" width="140" height="56" fill="#6b2226" stroke="#e2b969" stroke-width="2"/>
        <rect x="154" y="274" width="40" height="38" fill="#231214" stroke="#e2b969" stroke-width="1.6"/>
        <path d="M80 260 Q174 232 268 260 L244 224 Q174 208 104 224 Z" fill="url(#roofRed)" stroke="#4a1515" stroke-width="2"/>
        <rect x="108" y="316" width="132" height="24" rx="12" fill="#1b1414" fill-opacity="0.92" stroke="#e2b969" stroke-width="1.4"/>
        <text x="174" y="332" text-anchor="middle" font-size="12" font-weight="700" fill="#fefcbf">Retainers Hall</text>
        ${badgeTag(252, 228, b.retainers, '#3182ce')}
      </g>

      <!-- 3. INNER PAVILION (CONSORTS) - Upper-Right Courtyard -->
      <g class="map-building" role="button" tabindex="0" aria-label="Inner Pavilion" onclick="openRoom('consorts')">
        <ellipse cx="786" cy="316" rx="95" ry="16" fill="#000" opacity="0.32"/>
        <rect x="720" y="256" width="132" height="56" fill="#6b1d45" stroke="#f6ad55" stroke-width="2"/>
        <circle cx="786" cy="285" r="17" fill="#2d1022" stroke="#fbb6ce" stroke-width="2"/>
        <path d="M696 260 Q786 230 876 260 L846 222 Q786 206 726 222 Z" fill="url(#roofJade)" stroke="#1d4044" stroke-width="2"/>
        <!-- Hanging Lanterns -->
        <circle cx="732" cy="272" r="5" fill="#f6ad55" class="lantern-glow"/>
        <circle cx="840" cy="272" r="5" fill="#f6ad55" class="lantern-glow"/>
        <rect x="718" y="316" width="136" height="24" rx="12" fill="#1b1414" fill-opacity="0.92" stroke="#fbb6ce" stroke-width="1.4"/>
        <text x="786" y="332" text-anchor="middle" font-size="12" font-weight="700" fill="#fed7e2">Inner Pavilion</text>
        ${badgeTag(856, 226, b.consorts, '#d53f8c')}
      </g>

      <!-- 4. IMPERIAL ACADEMY - Lower-Left Courtyard -->
      <g class="map-building" role="button" tabindex="0" aria-label="Imperial Academy" onclick="openRoom('academy')">
        <ellipse cx="195" cy="468" rx="88" ry="16" fill="#000" opacity="0.32"/>
        <rect x="131" y="410" width="128" height="54" fill="#284b63" stroke="#90cdf4" stroke-width="2"/>
        <rect x="175" y="428" width="40" height="36" fill="#172a3a" stroke="#90cdf4" stroke-width="1.6"/>
        <path d="M109 414 Q195 388 281 414 L257 380 Q195 366 133 380 Z" fill="url(#roofJade)" stroke="#1a365d" stroke-width="2"/>
        <rect x="127" y="468" width="136" height="24" rx="12" fill="#1b1414" fill-opacity="0.92" stroke="#90cdf4" stroke-width="1.4"/>
        <text x="195" y="484" text-anchor="middle" font-size="12" font-weight="700" fill="#bee3f8">Imperial Academy</text>
        ${badgeTag(266, 384, b.academy, '#319795')}
      </g>

      <!-- 5. ROYAL NURSERY (HEIRS) - Lower-Right Courtyard -->
      <g class="map-building" role="button" tabindex="0" aria-label="Royal Nursery" onclick="openRoom('heirs')">
        <ellipse cx="765" cy="468" rx="86" ry="16" fill="#000" opacity="0.32"/>
        <rect x="704" y="412" width="122" height="52" fill="#7b341e" stroke="#fbd38d" stroke-width="2"/>
        <rect x="748" y="428" width="34" height="36" fill="#32160c" stroke="#fbd38d" stroke-width="1.6"/>
        <path d="M684 416 Q765 390 846 416 L822 380 Q765 366 708 380 Z" fill="url(#roofRed)" stroke="#5b1e1e" stroke-width="2"/>
        <rect x="702" y="468" width="126" height="24" rx="12" fill="#1b1414" fill-opacity="0.92" stroke="#fbd38d" stroke-width="1.4"/>
        <text x="765" y="484" text-anchor="middle" font-size="12" font-weight="700" fill="#feebc8">Royal Nursery</text>
        ${badgeTag(830, 384, b.heirs, '#dd6b20')}
      </g>

      <!-- 6. WAR COMMAND GATE (CAMPAIGN) - Front Center Gate -->
      <g class="map-building" role="button" tabindex="0" aria-label="Campaign Gate" onclick="openRoom('campaign')">
        <ellipse cx="480" cy="472" rx="108" ry="18" fill="#000" opacity="0.36"/>
        <rect x="394" y="408" width="172" height="60" fill="#4a5568" stroke="#f6ad55" stroke-width="2"/>
        <path d="M452 468 V434 Q480 416 508 434 V468 Z" fill="#1a1210" stroke="#f6ad55" stroke-width="2"/>
        <!-- Battlements & Flags -->
        <path d="M372 410 Q480 382 588 410 L562 374 Q480 356 398 374 Z" fill="url(#roofRed)" stroke="#4a1515" stroke-width="2"/>
        <line x1="408" y1="376" x2="408" y2="342" stroke="#f6c945" stroke-width="2.5"/>
        <polygon points="408,342 432,350 408,358" fill="#e53e3e"/>
        <line x1="552" y1="376" x2="552" y2="342" stroke="#f6c945" stroke-width="2.5"/>
        <polygon points="552,342 528,350 552,358" fill="#e53e3e"/>
        <rect x="404" y="472" width="152" height="25" rx="12" fill="#742a2a" stroke="#f6c945" stroke-width="1.8"/>
        <text x="480" y="489" text-anchor="middle" font-size="12" font-weight="700" fill="#fff">⚔ Campaign Gate</text>
        ${badgeTag(568, 376, b.campaign, '#38a169')}
      </g>
    </svg>`;
  }

  return {
    icon,
    lordPortrait,
    retainerPortrait,
    consortPortrait,
    heirPortrait,
    bossPortrait,
    palaceMapSvg
  };
})();
