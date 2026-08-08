const feed = document.querySelector('#feed');
const events = document.querySelector('#events');
const reloadButton = document.querySelector('#reloadButton');
const connectionBadge = document.querySelector('#connectionBadge');
const state = { profile: 'fast', profiles: [], items: [], liked: new Set() };

function escapeHtml(value) {
  return String(value).replace(/[&<>'"]/g, char => ({'&':'&amp;','<':'&lt;','>':'&gt;',"'":'&#39;','"':'&quot;'}[char]));
}

function addEvent(name, detail, kind) {
  const row = document.createElement('div');
  row.className = 'event ' + (kind || '');
  row.innerHTML = '<i></i><span><b>' + escapeHtml(name) + '</b><small>' + escapeHtml(detail) + '</small></span>';
  events.prepend(row);
  while (events.children.length > 8) events.lastElementChild.remove();
}

function renderSkeletons() {
  feed.innerHTML = Array.from({length: 4}, () =>
    '<div class="skeleton-card"><div class="sk short"></div><div class="sk title"></div><div class="sk line"></div><div class="sk line"></div></div>'
  ).join('');
}

function cardMarkup(item) {
  const colors = {acid:'var(--acid)', coral:'var(--coral)', violet:'var(--violet)', blue:'var(--blue)'};
  return '<article class="feed-card" data-item="' + item.id + '" style="--accent:' + (colors[item.accent] || 'var(--acid)') + '">' +
    '<small>' + escapeHtml(item.category) + '</small>' +
    '<h3>' + escapeHtml(item.title) + '</h3>' +
    '<p>' + escapeHtml(item.summary) + '</p>' +
    '<div class="card-foot"><span>' + escapeHtml(item.readTime) + '</span><button class="like ' + (state.liked.has(item.id) ? 'liked' : '') + '" data-like="' + item.id + '" aria-label="Like article">' + (state.liked.has(item.id) ? '♥' : '♡') + '</button></div>' +
  '</article>';
}

function showFailure(message, keepPartial) {
  const failure = '<div class="failure-card"><b>Request interrupted.</b><p>' + escapeHtml(message) + '</p><button data-retry>Retry scenario</button></div>';
  if (keepPartial) feed.insertAdjacentHTML('beforeend', failure); else feed.innerHTML = failure;
}

async function runScenario() {
  const failure = document.querySelector('#failureMode').value;
  state.items = [];
  renderSkeletons();
  events.innerHTML = '';
  addEvent('loading', 'Skeleton geometry reserved immediately.', 'active');
  reloadButton.disabled = true;
  reloadButton.firstChild.textContent = 'Scenario running… ';
  const seed = Math.floor(Date.now() / 1000) % 100000;

  try {
    if (failure === 'request' || state.profile === 'offline') {
      const response = await fetch('/api/feed?profile=' + encodeURIComponent(state.profile) + '&failure=' + (failure === 'request' ? 'request' : 'none') + '&seed=' + seed);
      if (!response.ok) throw new Error('No payload arrived. The original layout remains stable.');
      state.items = await response.json();
      feed.innerHTML = state.items.map(cardMarkup).join('');
      addEvent('success', 'Full response committed to the view.', 'success');
    } else {
      const response = await fetch('/api/stream?profile=' + encodeURIComponent(state.profile) + '&failure=' + encodeURIComponent(failure) + '&seed=' + seed);
      if (!response.ok || !response.body) throw new Error('The stream could not be opened.');
      const reader = response.body.getReader();
      const decoder = new TextDecoder();
      let buffer = '';
      let firstItem = true;
      let streamFailed = false;

      while (true) {
        const chunk = await reader.read();
        if (chunk.done) break;
        buffer += decoder.decode(chunk.value, {stream:true});
        const lines = buffer.split('\n');
        buffer = lines.pop() || '';
        for (const line of lines) {
          if (!line.trim()) continue;
          const message = JSON.parse(line);
          if (message.type === 'error') {
            streamFailed = true;
            showFailure(message.message, state.items.length > 0);
            addEvent('partial failure', 'Existing content kept; missing chunks explained.', 'error');
            continue;
          }
          if (firstItem) {
            feed.innerHTML = '';
            firstItem = false;
          }
          state.items.push(message.item);
          feed.insertAdjacentHTML('beforeend', cardMarkup(message.item));
          addEvent('chunk received', message.item.title, 'success');
        }
      }
      if (!streamFailed) addEvent('success', 'All stream chunks committed.', 'success');
    }
    await loadRuns();
  } catch (exception) {
    showFailure(exception.message, state.items.length > 0);
    addEvent('error', exception.message, 'error');
  } finally {
    reloadButton.disabled = false;
    reloadButton.firstChild.textContent = 'Run the scenario ';
  }
}

function showToast(message, bad) {
  const toast = document.querySelector('#toast');
  toast.textContent = message;
  toast.className = 'toast show ' + (bad ? 'bad' : '');
  window.clearTimeout(showToast.timer);
  showToast.timer = window.setTimeout(() => toast.className = 'toast', 2300);
}

async function toggleLike(button) {
  const itemId = Number(button.dataset.like);
  const wasLiked = state.liked.has(itemId);
  const nextLiked = !wasLiked;
  if (nextLiked) state.liked.add(itemId); else state.liked.delete(itemId);
  button.classList.toggle('liked', nextLiked);
  button.textContent = nextLiked ? '♥' : '♡';
  addEvent('optimistic', 'Heart updated before server confirmation.', 'active');

  const forceBox = document.querySelector('#forceRollback');
  const forceFailure = forceBox.checked;
  forceBox.checked = false;
  try {
    const response = await fetch('/api/reactions', {
      method:'POST',
      headers:{'Content-Type':'application/json'},
      body:JSON.stringify({itemId, liked:nextLiked, profile:state.profile, forceFailure})
    });
    if (!response.ok) throw new Error('Server rejected the change.');
    addEvent('confirmed', 'Optimistic state matched the server.', 'success');
    showToast('Update confirmed', false);
  } catch {
    if (wasLiked) state.liked.add(itemId); else state.liked.delete(itemId);
    button.classList.toggle('liked', wasLiked);
    button.textContent = wasLiked ? '♥' : '♡';
    addEvent('rollback', 'Previous heart state restored.', 'error');
    showToast('Update failed — rolled back', true);
  }
  loadRuns();
}

async function loadProfiles() {
  state.profiles = await fetch('/api/profiles').then(response => response.json());
  const target = document.querySelector('#profiles');
  target.innerHTML = state.profiles.map(profile =>
    '<button class="profile ' + (profile.key === state.profile ? 'active' : '') + '" data-profile="' + profile.key + '"><b>' + escapeHtml(profile.label) + '</b><span>' + profile.baseLatencyMs + 'ms base · ' + Math.round(profile.failureRate * 100) + '% loss</span></button>'
  ).join('');
  target.addEventListener('click', event => {
    const button = event.target.closest('[data-profile]');
    if (!button) return;
    state.profile = button.dataset.profile;
    target.querySelectorAll('.profile').forEach(item => item.classList.toggle('active', item === button));
    connectionBadge.textContent = state.profiles.find(profile => profile.key === state.profile).label.toUpperCase();
    addEvent('profile changed', 'Next run uses ' + connectionBadge.textContent + '.', 'active');
  });
}

async function loadRuns() {
  const target = document.querySelector('#runRows');
  try {
    const runs = await fetch('/api/history').then(response => response.json());
    target.innerHTML = runs.length ? runs.map(run =>
      '<div class="run-row"><code>#' + run.id + '</code><b>' + escapeHtml(run.profile.toUpperCase()) + '</b><span>' + escapeHtml(run.strategy) + '</span><strong class="' + (run.success ? 'ok' : 'fail') + '">' + (run.success ? 'SUCCESS' : 'FAILED') + ' · ' + run.durationMs + 'ms</strong><span>' + escapeHtml(run.message) + '</span></div>'
    ).join('') : '<p class="muted">No runs recorded yet.</p>';
  } catch {
    target.innerHTML = '<p class="muted">The run log is temporarily unavailable.</p>';
  }
}

feed.addEventListener('click', event => {
  const like = event.target.closest('[data-like]');
  if (like) toggleLike(like);
  if (event.target.closest('[data-retry]')) runScenario();
});
reloadButton.addEventListener('click', runScenario);
document.querySelector('#miniReload').addEventListener('click', runScenario);
document.querySelector('#refreshRuns').addEventListener('click', loadRuns);

Promise.all([
  loadProfiles(),
  fetch('/api/reactions').then(response => response.json()).then(rows => rows.forEach(row => { if (row.liked) state.liked.add(row.itemId); }))
]).then(runScenario).catch(() => showFailure('The lab could not initialize.', false));
loadRuns();
