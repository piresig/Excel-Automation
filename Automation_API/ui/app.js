const state = {
  project: {},
  circuits: [],
  pages: [],
  projectPages: [],
  fileTypes: [
    { value: 0, label: 'Schematic' },
    { value: 1, label: 'Line Diagram' },
    { value: 5, label: 'Cover Page' },
    { value: 9, label: '2D Layout' },
    { value: 12, label: 'Scheme mixed' }
  ],
  sweProject: {},
  configurations: {},
  selectedIds: new Set(),
  pending: new Map(),
  currentMacroModalMode: 'create',
  editingMacroId: null,
  currentMacroVariables: []
};

window.EXA = {
  receive(raw) {
    const response = JSON.parse(raw);
    const requestId = response.RequestId || response.requestId;
    let resolver = requestId ? state.pending.get(requestId) : null;

    if (!resolver && state.pending.size === 1) {
      const first = state.pending.entries().next().value;
      resolver = first[1];
      state.pending.delete(first[0]);
    } else if (resolver) {
      state.pending.delete(requestId);
    }

    if (!resolver) return;

    const success = response.Success !== undefined ? response.Success : response.success;
    const payload = response.Payload !== undefined ? response.Payload : response.payload;
    const error = response.Error || response.error || 'Unexpected failure';
    success ? resolver.resolve(payload) : resolver.reject(new Error(error));
  }
};

function send(action, payload = {}) {
  const requestId = `${Date.now()}-${Math.random().toString(16).slice(2)}`;
  const message = { requestId, action, payload };

  return new Promise((resolve, reject) => {
    state.pending.set(requestId, { resolve, reject });
    if (window.chrome && window.chrome.webview) {
      window.chrome.webview.postMessage(JSON.stringify(message));
    } else {
      reject(new Error('WebView2 is not available. Open this screen through the SWE add-in.'));
    }
  });
}

function asNumber(value, fallback = 0) {
  if (value === null || value === undefined || value === '') return fallback;
  const parsed = Number(String(value).replace(',', '.'));
  return Number.isFinite(parsed) ? parsed : fallback;
}

function formatNumber(value, suffix = '') {
  return asNumber(value).toLocaleString('en-US', { maximumFractionDigits: 2 }) + suffix;
}

function normalizeKey(name) {
  return name.charAt(0).toLowerCase() + name.slice(1);
}

function getValue(obj, name, fallback = '') {
  if (!obj) return fallback;
  if (obj[name] !== undefined && obj[name] !== null) return obj[name];
  const camel = normalizeKey(name);
  if (obj[camel] !== undefined && obj[camel] !== null) return obj[camel];
  return fallback;
}

function showToast(message) {
  const toast = document.getElementById('toast');
  toast.textContent = message;
  toast.hidden = false;
  setTimeout(() => { toast.hidden = true; }, 4200);
}

function isProjectResolved(result) {
  if (!result) return false;
  const detected = result.projectDetected === true || result.ProjectDetected === true;
  const projectId = asNumber(result.projectId !== undefined ? result.projectId : result.ProjectId, 0);
  const sweProject = result.sweProject || result.SweProject;
  const sweOpened = sweProject && (sweProject.opened === true || sweProject.Opened === true);
  return detected || projectId > 0 || sweOpened;
}

async function tryOpenWorkspaceFromResult(result, successMessage) {
  if (isProjectResolved(result)) {
    await openWorkspace();
    if (successMessage) showToast(successMessage);
    return true;
  }

  try {
    const data = await send('getState');
    if (isProjectResolved(data)) {
      await openWorkspace();
      if (successMessage) showToast(successMessage);
      return true;
    }
  } catch (err) {
  }

  return false;
}

async function runStartAction(action, successMessage) {
  setStartBusy(true);
  try {
    const result = await send(action);
    if (await tryOpenWorkspaceFromResult(result, successMessage)) return;

    if (result && result.waitingForProject) {
      showToast(result.instruction || 'Use the SOLIDWORKS Electrical Project Manager, then return to EXA.');
      await startProjectManagerMonitor(successMessage);
      return;
    }

    if (result && (result.cancelled || result.canceled)) {
      showToast('Operation canceled.');
      return;
    }

    await startProjectManagerMonitor(successMessage);
  } catch (err) {
    showToast(err.message);
  } finally {
    setStartBusy(false);
  }
}

function setStartBusy(isBusy) {
  document.querySelectorAll('.start-option').forEach(btn => {
    btn.disabled = isBusy;
    btn.classList.toggle('busy', isBusy);
  });
}

async function startProjectManagerMonitor(successMessage) {
  const startedAt = Date.now();
  while (Date.now() - startedAt < 180000) {
    await delay(1200);
    try {
      if (await tryOpenWorkspaceFromResult(await send('pollProjectManager'), successMessage)) return;
    } catch (err) {
    }
    try {
      if (await tryOpenWorkspaceFromResult(await send('detectActiveProject'), successMessage)) return;
    } catch (err) {
    }
  }
  showToast('EXA did not detect an open project. Open/select the project in SWE, then try again.');
}

function delay(ms) {
  return new Promise(resolve => setTimeout(resolve, ms));
}

async function autoDetectActiveProject() {
  const startedAt = Date.now();
  while (Date.now() - startedAt < 12000) {
    try {
      if (await tryOpenWorkspaceFromResult(await send('detectActiveProject'), null)) return;
    } catch (err) {
    }
    try {
      if (await tryOpenWorkspaceFromResult(await send('getState'), null)) return;
    } catch (err) {
    }
    await delay(1000);
  }
}

async function openWorkspace() {
  const startScreen = document.getElementById('startScreen');
  const configApp = document.getElementById('configApp');
  startScreen.hidden = true;
  startScreen.classList.add('is-hidden');
  startScreen.style.display = 'none';
  configApp.hidden = false;
  configApp.removeAttribute('hidden');
  configApp.classList.remove('is-hidden');
  configApp.style.display = 'block';
  showSection('project');
  await loadState();
  await loadConfigurations();
}

function backToStart() {
  const startScreen = document.getElementById('startScreen');
  const configApp = document.getElementById('configApp');
  configApp.hidden = true;
  configApp.classList.add('is-hidden');
  configApp.style.display = 'none';
  startScreen.hidden = false;
  startScreen.removeAttribute('hidden');
  startScreen.classList.remove('is-hidden');
  startScreen.style.display = 'grid';
}

function showSection(section) {
  document.querySelectorAll('.section').forEach(el => el.classList.remove('visible'));
  document.getElementById(`section-${section}`).classList.add('visible');
  document.querySelectorAll('.nav-item').forEach(btn => btn.classList.toggle('active', btn.dataset.section === section));
  if (section === 'configurations') {
    loadConfigurations().catch(err => showToast(err.message));
  }
}

async function loadState() {
  const data = await send('getState');
  render(data);
  return data;
}

async function loadProjectPages() {
  try {
    const data = await send('getProjectPages');
    state.projectPages = data.pages || data.Pages || [];
    state.fileTypes = data.fileTypes || data.FileTypes || state.fileTypes;
  } catch (err) {
    state.projectPages = [];
  }

  renderFileTypeOptions();
  renderPageOptions();
}

function render(data) {
  state.project = data.project || data.Project || {};
  state.circuits = data.circuits || data.Circuits || [];
  state.pages = data.pages || data.Pages || [];
  state.sweProject = data.sweProject || data.SweProject || {};
  ensureCircuitIds();
  pruneSelection();

  document.getElementById('projectName').value = getValue(state.project, 'Name', 'Default');
  document.getElementById('commandVoltage').value = getValue(state.project, 'CommandVoltage', '');
  document.getElementById('powerVoltage').value = getValue(state.project, 'PowerVoltage', '');

  renderSweProject();
  renderMetrics();
  renderMacroList();
  renderCircuitTable();
  renderPages();
}

function renderSweProject() {
  const opened = getValue(state.sweProject, 'opened', false) === true;
  const name = getValue(state.sweProject, 'name', '');
  const id = getValue(state.sweProject, 'id', '');
  document.getElementById('sweProjectName').textContent = opened ? (name || 'Active project') : 'No project detected';
  document.getElementById('sweProjectId').textContent = opened ? `ID: ${id || 'not returned'}` : 'Open or select a project in SOLIDWORKS Electrical';
}

function renderMetrics() {
  const totalPower = state.circuits.reduce((sum, c) => sum + asNumber(getValue(c, 'LoadPower')), 0);
  const pending = state.circuits.filter(c => !getValue(c, 'MacroId') || asNumber(getValue(c, 'LoadPower')) <= 0).length;
  document.getElementById('metricCircuits').textContent = state.circuits.length;
  document.getElementById('metricPending').textContent = pending;
  document.getElementById('metricPower').textContent = formatNumber(totalPower, ' W');
}

function filteredCircuits() {
  const filter = document.getElementById('filterInput').value.toLowerCase().trim();
  return state.circuits.filter(c => {
    const text = [
      getValue(c, 'MacroName'),
      getValue(c, 'MacroId'),
      getValue(c, 'CircuitIdentification'),
      getValue(c, 'CircuitDescription')
    ].join(' ').toLowerCase();
    return !filter || text.includes(filter);
  });
}

function renderMacroList() {
  const list = document.getElementById('macroList');
  const rows = filteredCircuits();

  if (!rows.length) {
    list.innerHTML = '<div class="empty-card">No macros found.</div>';
    updateSelectionCount();
    return;
  }

  list.innerHTML = rows.map(c => {
    const id = String(getValue(c, 'Id'));
    const macroId = getValue(c, 'MacroId');
    const macroName = getValue(c, 'MacroName') || `Macro ID ${macroId || '-'}`;
    const description = getValue(c, 'CircuitDescription') || 'No description';
    const power = getValue(c, 'LoadPower');
    return `
      <article class="macro-row">
        <input type="checkbox" class="row-check" data-id="${escapeHtml(id)}" ${state.selectedIds.has(id) ? 'checked' : ''} />
        <div>
          <strong>${escapeHtml(macroName)}</strong>
          <span>ID ${escapeHtml(macroId || '-')} / ${escapeHtml(getValue(c, 'CircuitIdentification', '-'))}</span>
        </div>
        <small>${escapeHtml(description)}</small>
        <b>${formatNumber(power, ' W')}</b>
      </article>`;
  }).join('');

  list.querySelectorAll('.row-check').forEach(check => {
    check.addEventListener('change', () => {
      if (check.checked) state.selectedIds.add(check.dataset.id);
      else state.selectedIds.delete(check.dataset.id);
      renderCircuitTable();
      updateSelectionCount();
    });
  });

  updateSelectionCount();
}

function renderCircuitTable() {
  const body = document.getElementById('circuitsBody');
  if (!state.circuits.length) {
    body.innerHTML = '<tr><td colspan="5" class="empty">No circuits configured.</td></tr>';
    return;
  }

  body.innerHTML = state.circuits.map(c => {
    const id = String(getValue(c, 'Id'));
    const macroId = getValue(c, 'MacroId');
    return `
      <tr>
        <td><input type="checkbox" class="table-check" data-id="${escapeHtml(id)}" ${state.selectedIds.has(id) ? 'checked' : ''} /></td>
        <td>${escapeHtml(getValue(c, 'CircuitIdentification') || macroId || '-')}</td>
        <td>${escapeHtml(getValue(c, 'MacroName') || `Macro ID ${macroId || '-'}`)}</td>
        <td>${escapeHtml(getValue(c, 'CircuitDescription') || '')}</td>
        <td>${formatNumber(getValue(c, 'LoadPower'), ' W')}</td>
      </tr>`;
  }).join('');

  body.querySelectorAll('.table-check').forEach(check => {
    check.addEventListener('change', () => {
      if (check.checked) state.selectedIds.add(check.dataset.id);
      else state.selectedIds.delete(check.dataset.id);
      renderMacroList();
      updateSelectionCount();
    });
  });
}

function renderPages() {
  const list = document.getElementById('pagesList');
  if (!state.pages.length) {
    list.innerHTML = '<div class="empty-card">No pages calculated.</div>';
    return;
  }

  list.innerHTML = state.pages.map(page => {
    const macros = page.macros || page.Macros || [];
    return `
      <article class="page-card">
        <header>
          <strong>${escapeHtml(getValue(page, 'book', 'Auto'))}</strong>
          <span>Page ${escapeHtml(getValue(page, 'pageMark', '1'))} - ${escapeHtml(getValue(page, 'page', 'Auto'))}</span>
        </header>
        <ul>
          ${macros.map(m => `<li><b>${escapeHtml(getValue(m, 'circuit', ''))}</b><span>${escapeHtml(getValue(m, 'macroName', ''))}</span></li>`).join('')}
        </ul>
      </article>`;
  }).join('');
}

function updateSelectionCount() {
  document.getElementById('selectionCount').textContent = `${state.selectedIds.size} selected`;
  const all = document.getElementById('selectAllCircuits');
  all.checked = state.circuits.length > 0 && state.selectedIds.size === state.circuits.length;
  updateEditMacroButton();
}

function ensureCircuitIds() {
  state.circuits.forEach((c, index) => {
    if (!getValue(c, 'Id')) {
      c.Id = `legacy-${getValue(c, 'MacroId', 'macro')}-${index}-${Date.now()}`;
    }
  });
}

function pruneSelection() {
  const validIds = new Set(state.circuits.map(c => String(getValue(c, 'Id'))));
  Array.from(state.selectedIds).forEach(id => {
    if (!validIds.has(String(id))) state.selectedIds.delete(id);
  });
}

function updateEditMacroButton() {
  const button = document.getElementById('editMacroBtn');
  if (!button) return;
  button.disabled = state.selectedIds.size !== 1;
}

function escapeHtml(value) {
  return String(value ?? '').replace(/[&<>'"]/g, char => ({
    '&': '&amp;', '<': '&lt;', '>': '&gt;', "'": '&#039;', '"': '&quot;'
  }[char]));
}

function collectProject() {
  return {
    name: document.getElementById('projectName').value || 'Default',
    commandVoltage: asNumber(document.getElementById('commandVoltage').value),
    powerVoltage: asNumber(document.getElementById('powerVoltage').value)
  };
}

async function loadConfigurations() {
  const result = await send('getUserConfigurations');
  const configurations = result.configurations || result.Configurations || {};
  const validation = result.validation || result.Validation || null;
  state.configurations = configurations;
  renderConfigurations(configurations);
  renderConfigurationValidation(validation);
  return result;
}

function renderConfigurations(configurations) {
  setInputValue('configApplicationDataFolder', getValue(configurations, 'ApplicationDataFolder', ''));
  document.getElementById('configUseFullPageAutomatically').checked = getValue(configurations, 'UseFullPageAutomatically', true) === true;
  document.getElementById('configUseCustomUsableArea').checked = getValue(configurations, 'UseCustomUsableArea', false) === true;
  setInputValue('configUsableMinX', getValue(configurations, 'UsableMinX', 0));
  setInputValue('configUsableMinY', getValue(configurations, 'UsableMinY', 40));
  setInputValue('configUsableMaxX', getValue(configurations, 'UsableMaxX', 400));
  setInputValue('configUsableMaxY', getValue(configurations, 'UsableMaxY', 280));
  updateCustomAreaFields();
}

function setInputValue(id, value) {
  const input = document.getElementById(id);
  if (input) input.value = value ?? '';
}

function collectConfigurations() {
  const minX = asNumber(document.getElementById('configUsableMinX').value, 0);
  const minY = asNumber(document.getElementById('configUsableMinY').value, 40);
  const maxX = asNumber(document.getElementById('configUsableMaxX').value, 400);
  const maxY = asNumber(document.getElementById('configUsableMaxY').value, 280);
  return {
    applicationDataFolder: document.getElementById('configApplicationDataFolder').value.trim(),
    useFullPageAutomatically: document.getElementById('configUseFullPageAutomatically').checked,
    useCustomUsableArea: document.getElementById('configUseCustomUsableArea').checked,
    usableMinX: minX,
    usableMinY: minY,
    usableMaxX: maxX,
    usableMaxY: maxY
  };
}

function updateCustomAreaFields() {
  const enabled = document.getElementById('configUseCustomUsableArea').checked;
  document.querySelectorAll('.custom-area-field').forEach(field => {
    field.hidden = !enabled;
  });
  ['configUsableMinX', 'configUsableMinY', 'configUsableMaxX', 'configUsableMaxY'].forEach(id => {
    document.getElementById(id).disabled = !enabled;
  });
}

async function saveConfigurations(event) {
  event.preventDefault();
  const result = await send('saveUserConfigurations', collectConfigurations());
  const configurations = result.configurations || result.Configurations || {};
  const validation = result.validation || result.Validation || null;
  state.configurations = configurations;
  renderConfigurations(configurations);
  renderConfigurationValidation(validation);
  showToast('Configurations saved.');
}

async function validateConfigurations() {
  const validation = await send('validateUserConfigurations', collectConfigurations());
  renderConfigurationValidation(validation);
  showToast(getValue(validation, 'Message', 'Validation completed.'));
}

function renderConfigurationValidation(validation) {
  const appStatus = document.getElementById('applicationDataFolderStatus');
  const macroStatus = document.getElementById('macroFolderStatus');
  if (!appStatus || !macroStatus) return;
  if (!validation) {
    appStatus.textContent = 'Application Data Folder: not validated';
    macroStatus.textContent = 'Macro Folder: not validated';
    appStatus.className = '';
    macroStatus.className = '';
    return;
  }

  const folderFound = getValue(validation, 'ApplicationDataFolderFound', false) === true;
  const macroRootFound = getValue(validation, 'MacroRootFound', false) === true;
  appStatus.textContent = folderFound ? 'Application Data Folder OK' : 'Application Data Folder not found';
  macroStatus.textContent = macroRootFound ? 'Macro Folder OK' : 'Macro folder not found';
  appStatus.className = folderFound ? 'ok' : 'error';
  macroStatus.className = macroRootFound ? 'ok' : 'warn';
}

async function saveProject(event) {
  event.preventDefault();
  const data = await send('saveProject', collectProject());
  render(data);
  showToast('Project voltages saved.');
}

function nextMacroId() {
  const ids = state.circuits.map(c => asNumber(getValue(c, 'MacroId'), 0));
  return Math.max(0, ...ids) + 1;
}

async function openMacroModal(mode = 'create', circuit = null) {
  state.currentMacroModalMode = mode;
  state.editingMacroId = mode === 'edit' && circuit ? String(getValue(circuit, 'Id')) : null;
  document.getElementById('macroForm').reset();
  document.getElementById('macroModalEyebrow').textContent = mode === 'edit' ? 'Edit Macro' : 'Add Macro';
  document.getElementById('macroModalTitle').textContent = 'Macro configuration';
  document.getElementById('macroSubmitBtn').textContent = mode === 'edit' ? 'Save Changes' : 'Add Macro';
  document.getElementById('modalMacroId').value = mode === 'edit' ? getValue(circuit, 'MacroId', nextMacroId()) : nextMacroId();
  document.getElementById('modalMacroName').value = mode === 'edit' ? getValue(circuit, 'MacroName', '') : '';
  document.getElementById('modalDescription').value = mode === 'edit' ? getValue(circuit, 'CircuitDescription', '') : '';
  document.getElementById('modalLoadPower').value = mode === 'edit' ? getValue(circuit, 'LoadPower', '') : '';
  document.getElementById('modalFileType').value = '0';
  if (mode === 'edit') {
    document.getElementById('modalFileType').value = String(getValue(circuit, 'PageFileType', 0));
  }
  const savedPageMode = getValue(circuit, 'PageMode', getValue(circuit, 'pageMode', ''));
  const editAsNewPage = mode === 'edit' && savedPageMode === 'new';
  document.getElementById('insertNewPage').checked = mode !== 'edit' || editAsNewPage;
  document.getElementById('insertExistingPage').checked = mode === 'edit' && !editAsNewPage;
  document.getElementById('modalQuantity').value = 1;
  const strategy = getValue(circuit, 'PlacementStrategy', getValue(circuit, 'placementStrategy', ''));
  document.getElementById('manualPositionToggle').checked = mode === 'edit' && strategy === 'manual';
  document.getElementById('modalPage').value = mode === 'edit' ? (getValue(circuit, 'PageTag', '') || getValue(circuit, 'PageMark', '')) : '';
  document.getElementById('modalPageDescription').value = mode === 'edit' ? getValue(circuit, 'PageDescription', '') : '';
  document.getElementById('modalPositionX').value = mode === 'edit' ? getValue(circuit, 'PositionX', 20) : 20;
  document.getElementById('modalPositionY').value = mode === 'edit' ? getValue(circuit, 'PositionY', 20) : 20;
  setMacroPlacementInfo('Select a macro to analyze geometry and calculate automatic placement.');
  resetMacroVariables(mode === 'edit' ? getValue(circuit, 'MacroVariables', getValue(circuit, 'macroVariables', [])) : []);
  await loadProjectPages();
  if (mode === 'edit') {
    selectExistingProjectPage(getValue(circuit, 'PageMark', ''), getValue(circuit, 'PageTag', getValue(circuit, 'pageTag', '')));
  }
  updatePageModeFields();
  updateInsertionModeFields();
  updateManualPositionFields();
  document.getElementById('macroModal').hidden = false;
  document.getElementById('macroModal').style.display = 'grid';
  if (mode === 'edit') {
    const macroId = asNumber(document.getElementById('modalMacroId').value, 0);
    if (macroId > 0) {
      analyzeSelectedMacro(macroId, document.getElementById('modalMacroName').value).catch(err => showToast(err.message));
      analyzeMacroVariablesForModal(macroId, document.getElementById('modalMacroName').value).catch(err => setMacroVariablesStatus(err.message, 'error'));
    }
  }
}

function closeMacroModal() {
  document.getElementById('macroModal').hidden = true;
  document.getElementById('macroModal').style.display = 'none';
  state.currentMacroModalMode = 'create';
  state.editingMacroId = null;
}

function selectExistingProjectPage(pageMark, pageTag = '') {
  const select = document.getElementById('modalExistingPage');
  const tagValue = String(pageTag || '').trim();
  const markValue = String(pageMark || '').trim();
  const value = tagValue || markValue;
  if (!value || !select) return;
  const option = Array.from(select.options).find(item =>
    String(item.value) === value ||
    String(item.dataset.mark || '') === markValue ||
    String(item.dataset.tag || '') === tagValue
  );
  if (option) {
    select.value = option.value;
    syncSelectedPageDescription();
    return;
  }

  const fallback = document.createElement('option');
  fallback.value = value;
  fallback.dataset.tag = value;
  fallback.dataset.mark = markValue;
  fallback.dataset.description = document.getElementById('modalPageDescription').value || '';
  fallback.textContent = `Current page (${value})`;
  select.appendChild(fallback);
  select.value = value;
  syncSelectedPageDescription();
}

async function openEditMacroModal() {
  const ids = Array.from(state.selectedIds);
  if (ids.length === 0) {
    showToast('Select one macro to edit.');
    return;
  }
  if (ids.length > 1) {
    showToast('Select only one macro to edit.');
    return;
  }

  const circuit = state.circuits.find(c => String(getValue(c, 'Id')) === String(ids[0]));
  if (!circuit) {
    showToast('Selected macro was not found.');
    return;
  }

  await openMacroModal('edit', circuit);
}

function renderFileTypeOptions() {
  const select = document.getElementById('modalFileType');
  const current = select.value || '0';
  select.innerHTML = state.fileTypes.map(type => {
    const value = getValue(type, 'value', 0);
    const label = getValue(type, 'label', `Type ${value}`);
    return `<option value="${escapeHtml(value)}">${escapeHtml(label)}</option>`;
  }).join('');
  select.value = current;
  if (!select.value) select.value = '0';
}

function renderPageOptions() {
  const select = document.getElementById('modalExistingPage');
  const fileType = asNumber(document.getElementById('modalFileType').value, 0);
  const pages = state.projectPages.filter(page => asNumber(getValue(page, 'fileType'), 0) === fileType);

  if (!pages.length) {
    select.innerHTML = '<option value="">No project pages found for this type</option>';
    updatePageModeFields();
    return;
  }

  select.innerHTML = pages.map(page => {
    const mark = getValue(page, 'mark', '');
    const tag = String(getValue(page, 'tag', mark)).trim();
    const description = getValue(page, 'description', '');
    const label = getValue(page, 'label', description ? `${description} (${tag})` : tag);
    return `<option value="${escapeHtml(tag)}" data-tag="${escapeHtml(tag)}" data-mark="${escapeHtml(mark)}" data-description="${escapeHtml(description)}">${escapeHtml(label)}</option>`;
  }).join('');
  syncSelectedPageDescription();
}

function updatePageModeFields() {
  const mode = getPageMode();
  const isNew = mode === 'new';
  document.getElementById('existingPageField').hidden = isNew;
  document.getElementById('newPageMarkField').hidden = true;
  document.getElementById('pageDescriptionField').hidden = !isNew;
  if (!isNew) {
    syncSelectedPageDescription();
  }
}

function getPageMode() {
  return document.getElementById('insertExistingPage').checked ? 'existing' : 'new';
}

function setPageMode(mode) {
  const isExisting = mode === 'existing';
  document.getElementById('insertExistingPage').checked = isExisting;
  document.getElementById('insertNewPage').checked = !isExisting;
  updatePageModeFields();
  recalculateModalPlacement();
}

function getInsertionMode() {
  return Math.max(1, Math.floor(asNumber(document.getElementById('modalQuantity').value, 1))) > 1 ? 'replicate' : 'single';
}

function setInsertionMode(mode) {
  updateInsertionModeFields();
}

function updateInsertionModeFields() {
  const replicate = getInsertionMode() === 'replicate';
  if (replicate) {
    document.getElementById('manualPositionToggle').checked = false;
  }
  updateManualPositionFields();
}

function syncSelectedPageDescription() {
  const select = document.getElementById('modalExistingPage');
  const selected = select.options[select.selectedIndex];
  document.getElementById('modalPage').value = select.value || '';
  if (getPageMode() === 'existing') {
    document.getElementById('modalPageDescription').value = selected ? (selected.dataset.description || '') : '';
  }
}

function updateManualPositionFields() {
  const manual = document.getElementById('manualPositionToggle').checked;
  document.querySelectorAll('.manual-position-field').forEach(field => {
    field.hidden = !manual;
  });
}

function setMacroPlacementInfo(message, kind = '') {
  const info = document.getElementById('macroPlacementInfo');
  if (!info) return;
  info.textContent = message;
  info.className = `muted ${kind}`.trim();
}

function recalculateModalPlacement() {
  const macroId = asNumber(document.getElementById('modalMacroId').value, 0);
  const macroName = document.getElementById('modalMacroName').value;
  if (macroId > 0 && macroName) {
    analyzeSelectedMacro(macroId, macroName).catch(err => showToast(err.message));
  }
}

async function analyzeSelectedMacro(macroId, macroName) {
  if (!macroId || macroId <= 0) {
    setMacroPlacementInfo('Select a macro to analyze geometry and calculate automatic placement.');
    return null;
  }

  setMacroPlacementInfo('Analyzing macro geometry...');
  try {
    const result = await send('analyzeMacroGeometry', {
      macroId,
      macroName,
      quantity: Math.max(1, Math.floor(asNumber(document.getElementById('modalQuantity').value, 1)))
    });
    renderMacroAnalysis(result);
    return result;
  } catch (err) {
    setMacroPlacementInfo(`Smart placement unavailable. Legacy grid will be used. ${err.message}`, 'warn');
    return null;
  }
}

function renderMacroAnalysis(result) {
  const success = getValue(result, 'success', false) === true;
  const message = getValue(result, 'message', '');
  const warnings = getValue(result, 'warnings', []);
  if (!success) {
    const warningText = Array.isArray(warnings) && warnings.length ? ` ${warnings.join(' ')}` : '';
    setMacroPlacementInfo(`Smart placement unavailable. Legacy grid will be used. ${message}${warningText}`, 'warn');
    return;
  }

  const geometry = getValue(result, 'geometry', {});
  const placement = getValue(result, 'placementHint', {});
  const pageLayout = getValue(result, 'pageLayout', {});
  const replicationPlan = getValue(result, 'replicationPlan', null);
  const boundingBox = getValue(result, 'boundingBox', {});
  const insertionBase = getValue(result, 'insertionBase', {});
  const offset = getValue(result, 'offsetFromInsertion', {});
  const predicted = getValue(placement, 'predictedBoundingBox', {});
  const usableArea = getValue(placement, 'usableArea', {});
  const width = getValue(geometry, 'Width', getValue(geometry, 'width', 0));
  const height = getValue(geometry, 'Height', getValue(geometry, 'height', 0));
  const source = getValue(placement, 'geometrySource', getValue(result, 'source', getValue(geometry, 'Source', getValue(geometry, 'source', '-'))));
  const fromCache = getValue(result, 'fromCache', false) === true;
  const category = getValue(placement, 'layoutCategory', getValue(geometry, 'LayoutCategory', getValue(geometry, 'layoutCategory', '-')));
  const strategy = getValue(placement, 'strategy', '-');
  const positionX = getValue(placement, 'positionX', 0);
  const positionY = getValue(placement, 'positionY', 0);
  const pageMark = getValue(placement, 'pageMark', 1);
  const widthRatio = getValue(pageLayout, 'widthRatio', 0);
  const heightRatio = getValue(pageLayout, 'heightRatio', 0);

  const lines = [
    `Size: ${formatNumber(width)} x ${formatNumber(height)} | Source: ${source}${fromCache ? ' | cache' : ''}`,
    `Insertion base: ${getValue(insertionBase, 'isKnown', getValue(insertionBase, 'IsKnown', false)) ? `${formatNumber(getValue(insertionBase, 'x', getValue(insertionBase, 'X', 0)))}, ${formatNumber(getValue(insertionBase, 'y', getValue(insertionBase, 'Y', 0)))}` : 'unknown'}`,
    `Offset center: ${getValue(offset, 'isKnown', getValue(offset, 'IsKnown', false)) ? `${formatNumber(getValue(offset, 'centerX', getValue(offset, 'CenterX', 0)))}, ${formatNumber(getValue(offset, 'centerY', getValue(offset, 'CenterY', 0)))}` : 'approximate'}`,
    `Category: ${category} | Strategy: ${strategy}`,
    `Predicted position: X=${formatNumber(positionX)}, Y=${formatNumber(positionY)} | Page=${pageMark}`,
    `Usable area: ${formatNumber(getValue(usableArea, 'MinX', 0))},${formatNumber(getValue(usableArea, 'MinY', 0))} - ${formatNumber(getValue(usableArea, 'MaxX', 0))},${formatNumber(getValue(usableArea, 'MaxY', 0))}`,
    `Predicted box: ${formatNumber(getValue(predicted, 'MinX', getValue(boundingBox, 'MinX', 0)))},${formatNumber(getValue(predicted, 'MinY', getValue(boundingBox, 'MinY', 0)))} - ${formatNumber(getValue(predicted, 'MaxX', getValue(boundingBox, 'MaxX', 0)))},${formatNumber(getValue(predicted, 'MaxY', getValue(boundingBox, 'MaxY', 0)))}`,
    `Page ratio: W=${formatNumber(widthRatio * 100, '%')}, H=${formatNumber(heightRatio * 100, '%')}`
  ];
  if (replicationPlan) {
    const requested = getValue(replicationPlan, 'RequestedQuantity', getValue(replicationPlan, 'requestedQuantity', 0));
    const fitted = getValue(replicationPlan, 'FittedQuantity', getValue(replicationPlan, 'fittedQuantity', 0));
    const rows = getValue(replicationPlan, 'Rows', getValue(replicationPlan, 'rows', 0));
    const columns = getValue(replicationPlan, 'Columns', getValue(replicationPlan, 'columns', 0));
    const gapX = getValue(replicationPlan, 'GapX', getValue(replicationPlan, 'gapX', 0));
    const gapY = getValue(replicationPlan, 'GapY', getValue(replicationPlan, 'gapY', 0));
    lines.push(`Quantity: ${requested} | Fits: ${fitted}`);
    lines.push(`Grid preview: ${columns} columns x ${rows} rows | Gap X=${formatNumber(gapX)}, Y=${formatNumber(gapY)}`);
  }
  if (Array.isArray(warnings) && warnings.length) {
    lines.push(`Warnings: ${warnings.join(' | ')}`);
  }
  const placementWarnings = getValue(placement, 'warnings', []);
  if (Array.isArray(placementWarnings) && placementWarnings.length) {
    lines.push(`Placement warnings: ${placementWarnings.join(' | ')}`);
  }
  setMacroPlacementInfo(lines.join('\n'), 'ok');
}

function resetMacroVariables(savedVariables = []) {
  state.currentMacroVariables = Array.isArray(savedVariables) ? savedVariables.map(variable => ({
    name: getValue(variable, 'Name', getValue(variable, 'name', '')),
    value: getValue(variable, 'Value', getValue(variable, 'value', '')),
    source: getValue(variable, 'Source', getValue(variable, 'source', 'saved')),
    entityType: getValue(variable, 'EntityType', getValue(variable, 'entityType', '')),
    handle: getValue(variable, 'Handle', getValue(variable, 'handle', '')),
    layer: getValue(variable, 'Layer', getValue(variable, 'layer', '')),
    line: asNumber(getValue(variable, 'Line', getValue(variable, 'line', 0)), 0),
    isSavedOnly: getValue(variable, 'IsSavedOnly', getValue(variable, 'isSavedOnly', false)) === true,
    warning: getValue(variable, 'Warning', getValue(variable, 'warning', ''))
  })).filter(variable => variable.name) : [];
  renderMacroVariables({ variables: state.currentMacroVariables, warnings: [] });
}

function setMacroVariablesStatus(message, kind = '') {
  const container = document.getElementById('macroVariables');
  if (!container) return;
  container.innerHTML = `<p class="muted ${escapeHtml(kind)}">${escapeHtml(message)}</p>`;
}

function mergeSavedMacroVariableValues(foundVariables, savedVariables) {
  const savedMap = new Map((savedVariables || []).map(variable => [String(getValue(variable, 'name', getValue(variable, 'Name', ''))).toUpperCase(), variable]));
  const merged = (foundVariables || []).map(variable => {
    const name = getValue(variable, 'name', getValue(variable, 'Name', ''));
    const saved = savedMap.get(String(name).toUpperCase());
    return {
      name,
      value: saved ? getValue(saved, 'value', getValue(saved, 'Value', '')) : getValue(variable, 'value', getValue(variable, 'Value', '')),
      source: getValue(variable, 'source', getValue(variable, 'Source', '')),
      entityType: getValue(variable, 'entityType', getValue(variable, 'EntityType', '')),
      handle: getValue(variable, 'handle', getValue(variable, 'Handle', '')),
      layer: getValue(variable, 'layer', getValue(variable, 'Layer', '')),
      line: asNumber(getValue(variable, 'line', getValue(variable, 'Line', 0)), 0),
      isSavedOnly: false,
      warning: getValue(variable, 'warning', getValue(variable, 'Warning', ''))
    };
  });

  savedMap.forEach(saved => {
    const name = getValue(saved, 'name', getValue(saved, 'Name', ''));
    if (name && !merged.some(variable => String(variable.name).toUpperCase() === String(name).toUpperCase())) {
      merged.push({
        name,
        value: getValue(saved, 'value', getValue(saved, 'Value', '')),
        source: getValue(saved, 'source', getValue(saved, 'Source', 'saved')),
        entityType: getValue(saved, 'entityType', getValue(saved, 'EntityType', '')),
        handle: getValue(saved, 'handle', getValue(saved, 'Handle', '')),
        layer: getValue(saved, 'layer', getValue(saved, 'Layer', '')),
        line: asNumber(getValue(saved, 'line', getValue(saved, 'Line', 0)), 0),
        isSavedOnly: true,
        warning: 'saved only'
      });
    }
  });

  return merged;
}

async function analyzeMacroVariablesForModal(macroId, macroName) {
  if (!macroId || macroId <= 0) {
    resetMacroVariables([]);
    return null;
  }

  const savedVariables = state.currentMacroVariables || [];
  setMacroVariablesStatus('Analyzing macro variables...');
  const result = await send('analyzeMacroVariables', { macroId, macroName });
  const foundVariables = getValue(result, 'variables', getValue(result, 'Variables', []));
  state.currentMacroVariables = mergeSavedMacroVariableValues(foundVariables, savedVariables);
  renderMacroVariables({
    variables: state.currentMacroVariables,
    warnings: getValue(result, 'warnings', getValue(result, 'Warnings', [])),
    structuredEwgAnalysisAvailable: getValue(result, 'structuredEwgAnalysisAvailable', getValue(result, 'StructuredEwgAnalysisAvailable', true))
  });
  return result;
}

function renderMacroVariables(result = {}) {
  const container = document.getElementById('macroVariables');
  if (!container) return;
  const variables = getValue(result, 'variables', state.currentMacroVariables || []);
  const warnings = getValue(result, 'warnings', []);
  const structured = getValue(result, 'structuredEwgAnalysisAvailable', true);
  const messages = [];
  if (Array.isArray(warnings) && warnings.length) {
    messages.push(...warnings.map(warning => `<p class="muted warn">${escapeHtml(warning)}</p>`));
  }
  if (structured === false) {
    messages.push('<p class="muted warn">EWG/DWG was not structurally analyzed. Visible drawing variables may have been missed.</p>');
  }
  if (!Array.isArray(variables) || !variables.length) {
    container.innerHTML = `${messages.join('')}<p class="muted">No macro variables found.</p>`;
    return;
  }

  container.innerHTML = messages.join('') + variables.map((variable, index) => {
    const name = getValue(variable, 'name', getValue(variable, 'Name', ''));
    const value = getValue(variable, 'value', getValue(variable, 'Value', ''));
    const source = getValue(variable, 'source', getValue(variable, 'Source', ''));
    const entity = getValue(variable, 'entityType', getValue(variable, 'EntityType', ''));
    const savedOnly = getValue(variable, 'isSavedOnly', getValue(variable, 'IsSavedOnly', false)) === true;
    const detail = [source, entity, savedOnly ? 'saved only' : ''].filter(Boolean).join(' | ');
    return `
      <div class="variable-row" data-index="${index}">
        <input value="${escapeHtml(name)}" readonly />
        <input value="${escapeHtml(value)}" placeholder="Value" data-variable-value="${index}" />
        <span class="variable-source">${escapeHtml(detail)}</span>
      </div>`;
  }).join('');
}

function collectMacroVariables() {
  const variables = (state.currentMacroVariables || []).map((variable, index) => ({
    name: getValue(variable, 'name', getValue(variable, 'Name', '')),
    value: document.querySelector(`[data-variable-value="${index}"]`)?.value || '',
    source: getValue(variable, 'source', getValue(variable, 'Source', '')),
    entityType: getValue(variable, 'entityType', getValue(variable, 'EntityType', '')),
    handle: getValue(variable, 'handle', getValue(variable, 'Handle', '')),
    layer: getValue(variable, 'layer', getValue(variable, 'Layer', '')),
    line: asNumber(getValue(variable, 'line', getValue(variable, 'Line', 0)), 0),
    isSavedOnly: getValue(variable, 'isSavedOnly', getValue(variable, 'IsSavedOnly', false)) === true,
    warning: getValue(variable, 'warning', getValue(variable, 'Warning', ''))
  })).filter(variable => variable.name);
  state.currentMacroVariables = variables;
  return variables;
}

async function selectMacroFromLibrary() {
  try {
    const selection = await send('selectMacroFromSwe');
    if (selection && (selection.canceled || selection.cancelled)) {
      showToast('Macro selection canceled.');
      return;
    }

    document.getElementById('modalMacroId').value = getValue(selection, 'macroId', nextMacroId());
    document.getElementById('modalMacroName').value = getValue(selection, 'macroName', `Macro ID ${getValue(selection, 'macroId', '')}`);
    const macroDescription = getValue(selection, 'macroDescription', '');
    const macroFileType = getValue(selection, 'macroFileType', '');
    if (macroDescription) {
      document.getElementById('modalDescription').value = macroDescription;
    }
    if (macroFileType !== '') {
      document.getElementById('modalFileType').value = String(macroFileType);
      renderPageOptions();
    }
    await analyzeSelectedMacro(
      asNumber(document.getElementById('modalMacroId').value, 0),
      document.getElementById('modalMacroName').value
    );
    await analyzeMacroVariablesForModal(
      asNumber(document.getElementById('modalMacroId').value, 0),
      document.getElementById('modalMacroName').value
    );
    showToast('Macro selected from the SWE library.');
  } catch (err) {
    if (!String(err.message || '').includes('Unsupported action: selectMacroFromSwe')) {
      throw err;
    }

    const data = await send('addMacroFromSwe', { quantity: 1 });
    if (data && (data.canceled || data.cancelled)) {
      showToast('Macro selection canceled.');
      return;
    }

    render(data);
    closeMacroModal();
    showSection('project');
    showToast('Macro selected from the SWE library and saved to Excel.');
  }
}

async function saveMacro(event) {
  event.preventDefault();
  const currentEditCircuit = state.currentMacroModalMode === 'edit'
    ? state.circuits.find(c => String(getValue(c, 'Id')) === String(state.editingMacroId))
    : null;
  const macroId = asNumber(document.getElementById('modalMacroId').value, nextMacroId());
  const macroName = document.getElementById('modalMacroName').value || `Macro ID ${macroId}`;
  const description = document.getElementById('modalDescription').value;
  const pageMode = getPageMode();
  const selectedPageOption = document.getElementById('modalExistingPage').selectedOptions[0];
  const pageTag = pageMode === 'existing'
    ? String(document.getElementById('modalExistingPage').value || '').trim()
    : '';
  const pageMark = pageMode === 'existing'
    ? asNumber(selectedPageOption ? selectedPageOption.dataset.mark : '', asNumber(pageTag, 0))
    : 0;
  const pageDescription = pageMode === 'existing'
    ? document.getElementById('modalPageDescription').value
    : document.getElementById('modalPageDescription').value.trim();
  const manualPosition = document.getElementById('manualPositionToggle').checked;
  if (pageMode === 'existing' && !pageTag) {
    showToast('Select a project page.');
    return;
  }
  if (pageMode === 'new' && !pageDescription) {
    showToast('Page description is required when inserting into a new page.');
    return;
  }
  if (macroId <= 0) {
    showToast('Enter a valid Macro/Circuit ID.');
    return;
  }

  const payload = {
    id: state.currentMacroModalMode === 'edit' ? state.editingMacroId : null,
    macroId,
    macroName,
    macroType: document.getElementById('modalFileType').selectedOptions[0]?.textContent || 'SWE Macro',
    circuitIdentification: state.currentMacroModalMode === 'edit'
      ? (getValue(currentEditCircuit, 'CircuitIdentification', '') || `CIR-${String(macroId).padStart(3, '0')}`)
      : `CIR-${String(macroId).padStart(3, '0')}`,
    circuitDescription: description,
    loadPower: asNumber(document.getElementById('modalLoadPower').value),
    powerUnit: 'W',
    voltage: asNumber(document.getElementById('powerVoltage').value || getValue(state.project, 'PowerVoltage')),
    phaseMode: 'tri',
    powerFactor: 0.92,
    positionMode: manualPosition ? 'manual' : 'auto',
    positionX: asNumber(document.getElementById('modalPositionX').value, 20),
    positionY: asNumber(document.getElementById('modalPositionY').value, 20),
    pageMode,
    pageMark,
    pageTag,
    pageFileType: asNumber(document.getElementById('modalFileType').value, 0),
    pageDescription,
    bookMark: 1,
    bookDescription: 'Default',
    macroVariables: collectMacroVariables()
  };

  if (state.currentMacroModalMode === 'edit') {
    await updateExistingMacro(payload);
    return;
  }

  if (getInsertionMode() === 'replicate') {
    await saveReplicatedMacro(payload);
    return;
  }

  const result = await send('addCircuit', payload);
  const data = getValue(result, 'state', result);
  render(data);
  closeMacroModal();
  const circuits = data.circuits || data.Circuits || [];
  const added = circuits[circuits.length - 1];
  const placement = getValue(result, 'placement', null);
  const placementWarnings = placement ? getValue(placement, 'warnings', getValue(placement, 'Warnings', [])) : [];
  const strategy = getValue(added, 'PlacementStrategy', getValue(added, 'placementStrategy', ''));
  const category = getValue(added, 'LayoutCategory', getValue(added, 'layoutCategory', ''));
  if (strategy === 'legacy-grid' && category === 'fallback' && payload.positionMode !== 'manual') {
    showToast('Macro added with legacy-grid fallback. Check Application Data Folder, macro folder, or SQLite geometry.');
  } else if (Array.isArray(placementWarnings) && placementWarnings.length) {
    showToast(`Macro added with warning: ${placementWarnings[0]}`);
  } else {
    showToast('Macro added.');
  }
}

async function updateExistingMacro(payload) {
  const result = await send('updateCircuit', payload);
  const data = getValue(result, 'state', result);
  render(data);
  if (payload.id) {
    state.selectedIds.clear();
    state.selectedIds.add(String(payload.id));
    renderMacroList();
    renderCircuitTable();
    updateSelectionCount();
  }
  closeMacroModal();

  const placement = getValue(result, 'placement', null);
  const placementWarnings = placement ? getValue(placement, 'warnings', getValue(placement, 'Warnings', [])) : [];
  if (payload.positionMode !== 'manual' && placement && getValue(placement, 'strategy', getValue(placement, 'Strategy', '')) === 'legacy-grid') {
    showToast('Macro updated with legacy-grid fallback. Check Application Data Folder, macro folder, or SQLite geometry.');
  } else if (Array.isArray(placementWarnings) && placementWarnings.length) {
    showToast(`Macro updated with warning: ${placementWarnings[0]}`);
  } else {
    showToast('Macro updated.');
  }
}

async function saveReplicatedMacro(payload) {
  payload.quantity = Math.max(1, Math.floor(asNumber(document.getElementById('modalQuantity').value, 1)));
  payload.positionMode = 'auto';

  const result = await send('replicateMacroPlacement', payload);
  const status = getValue(result, 'status', '');
  if (status === 'PARTIAL_FIT') {
    const plan = getValue(result, 'plan', {});
    renderReplicationPlan(plan);
    const action = await askPartialFitDecision(result);
    payload.partialFitDecision = action;
    const executionResult = await send('replicateMacroPlacement', payload);
    await handleReplicationExecutionResult(executionResult);
    return;
  }

  if (status === 'NO_FIT') {
    renderReplicationPlan(getValue(result, 'plan', {}));
    showToast(getValue(result, 'message', 'No macro copy fits on this page.'));
    return;
  }

  await handleReplicationExecutionResult(result);
}

async function handleReplicationExecutionResult(result) {
  const status = getValue(result, 'status', '');
  if (status === 'CANCELED') {
    showToast('Macro replication canceled.');
    return;
  }

  if (status === 'FAILED' || status === 'NO_FIT') {
    renderReplicationPlan(getValue(result, 'plan', {}));
    showToast(getValue(result, 'message', 'Macro replication failed.'));
    return;
  }

  const execution = getValue(result, 'execution', {});
  const data = getValue(result, 'state', result);
  if (data && (data.circuits || data.Circuits)) {
    render(data);
  } else {
    await loadState();
  }
  closeMacroModal();
  const inserted = getValue(execution, 'InsertedQuantity', getValue(result, 'insertedQuantity', 0));
  const pagesCreated = getValue(execution, 'PagesCreated', 0);
  showToast(status === 'FALLBACK' ? getValue(result, 'message', 'Inserted with fallback.') : `Macro replication added. Inserted: ${inserted}. Pages created: ${pagesCreated}.`);
}

function askPartialFitDecision(result) {
  const requested = getValue(result, 'requestedQuantity', 0);
  const fitted = getValue(result, 'fittedQuantity', 0);
  const remaining = getValue(result, 'remainingQuantity', Math.max(0, requested - fitted));
  document.getElementById('partialFitMessage').textContent =
    `Você solicitou ${requested} macros, mas apenas ${fitted} cabem em uma única linha horizontal nesta página. Restante: ${remaining}. O que deseja fazer?`;
  document.getElementById('partialFitOnlyBtn').textContent = `Alterar para ${fitted}`;
  document.getElementById('partialFitSplitBtn').textContent = 'Criar nova página para o restante';

  const modal = document.getElementById('partialFitModal');
  modal.hidden = false;
  modal.style.display = 'grid';

  return new Promise(resolve => {
    const cleanup = action => {
      modal.hidden = true;
      modal.style.display = 'none';
      document.getElementById('partialFitOnlyBtn').onclick = null;
      document.getElementById('partialFitSplitBtn').onclick = null;
      document.getElementById('partialFitCancelBtn').onclick = null;
      resolve(action);
    };

    document.getElementById('partialFitOnlyBtn').onclick = () => {
      document.getElementById('modalQuantity').value = Math.max(1, fitted);
      cleanup('adjust_to_max_fit');
    };
    document.getElementById('partialFitSplitBtn').onclick = () => cleanup('split_to_next_page');
    document.getElementById('partialFitCancelBtn').onclick = () => cleanup('cancel');
  });
}

function renderReplicationPlan(plan) {
  const requested = getValue(plan, 'RequestedQuantity', getValue(plan, 'requestedQuantity', 0));
  const fitted = getValue(plan, 'FittedQuantity', getValue(plan, 'fittedQuantity', 0));
  const rows = getValue(plan, 'Rows', getValue(plan, 'rows', 0));
  const columns = getValue(plan, 'Columns', getValue(plan, 'columns', 0));
  const gapX = getValue(plan, 'GapX', getValue(plan, 'gapX', 0));
  const gapY = getValue(plan, 'GapY', getValue(plan, 'gapY', 0));
  const status = getValue(plan, 'Status', getValue(plan, 'status', ''));
  const warnings = getValue(plan, 'Warnings', getValue(plan, 'warnings', []));
  const lines = [
    `Replication plan: ${status}`,
    `Requested: ${requested} | Fits: ${fitted} | Remaining: ${Math.max(0, requested - fitted)}`,
    `Grid: ${columns} columns x ${rows} rows`,
    `Calculated gap: X=${formatNumber(gapX)}, Y=${formatNumber(gapY)}`
  ];
  if (Array.isArray(warnings) && warnings.length) {
    lines.push(`Warnings: ${warnings.join(' | ')}`);
  }
  setMacroPlacementInfo(lines.join('\n'), status === 'FULL_FIT' ? 'ok' : 'warn');
}

async function addMultipleMacros() {
  const raw = prompt('How many macros do you want to add?', '2');
  if (raw === null) return;
  const quantity = Math.max(1, Math.floor(asNumber(raw, 1)));
  const data = await send('addMultipleMacrosFromSwe', { quantity });
  if (data && (data.cancelled || data.canceled)) {
    showToast('Macro selection canceled.');
    return;
  }
  render(data);
  showToast(`${quantity} macro(s) added.`);
}

async function removeSelected() {
  const ids = Array.from(state.selectedIds);
  if (!ids.length) return showToast('Select one or more macros.');
  if (!confirm(`Remove ${ids.length} selected macro(s)?`)) return;

  let data = null;
  for (const id of ids) {
    data = await send('removeCircuit', { id });
  }
  state.selectedIds.clear();
  render(data || await loadState());
  showToast('Selected macro(s) removed.');
}

async function duplicateSelected() {
  const ids = Array.from(state.selectedIds);
  if (!ids.length) return showToast('Select one or more macros.');
  const raw = prompt('Copies per selected macro:', '1');
  if (raw === null) return;
  const copies = Math.max(1, Math.floor(asNumber(raw, 1)));

  let data = null;
  for (const id of ids) {
    const base = state.circuits.find(c => getValue(c, 'Id') === id);
    const baseName = getValue(base, 'CircuitIdentification', 'Circuit');
    data = await send('duplicateCircuit', {
      id,
      copies,
      newIdentification: `${baseName} - copy`,
      positionXIncrement: 120,
      positionYIncrement: 0
    });
  }
  render(data || await loadState());
  showToast('Selected macro(s) duplicated.');
}

async function importToSwe() {
  document.getElementById('importLog').textContent = 'Validating and running Excel Automation...';
  await previewExcelAutomation();
  const result = await send('importToSwe');
  document.getElementById('importLog').textContent = JSON.stringify(result, null, 2);
  showToast(result.success ? 'Excel Automation completed.' : `Excel Automation returned: ${result.result || 'check the log'}`);
}

async function previewExcelAutomation() {
  document.getElementById('importLog').textContent = 'Generating Excel preview...';
  const result = await send('previewExcelAutomation');
  renderExcelPreview(result);
  document.getElementById('importLog').textContent = 'Preview generated.';
  showToast('Excel preview updated.');
  return result;
}

function renderExcelPreview(result) {
  const rows = result.sheet1 || result.Sheet1 || [];
  const debugPath = getValue(result, 'debugFilePath', '');
  document.getElementById('previewPath').textContent = debugPath ? `Debug copy: ${debugPath}` : 'Preview generated.';

  const body = document.getElementById('excelPreviewBody');
  if (!rows.length) {
    body.innerHTML = '<tr><td colspan="11" class="empty">No rows found in Sheet1 from row 6.</td></tr>';
    return;
  }

  body.innerHTML = rows.map(row => {
    const values = getValue(row, 'Values', getValue(row, 'values', []));
    const rowNumber = getValue(row, 'RowNumber', getValue(row, 'rowNumber', ''));
    const cells = Array.from({ length: 10 }, (_, index) => escapeHtml(values[index] || ''));
    return `
      <tr>
        <td>${escapeHtml(rowNumber)}</td>
        ${cells.map(value => `<td>${value}</td>`).join('')}
      </tr>`;
  }).join('');
}

function bindEvents() {
  document.getElementById('createProjectBtn').addEventListener('click', () => runStartAction('createProject', 'Project selected/opened from SWE Project Manager.'));
  document.getElementById('modifyProjectBtn').addEventListener('click', () => runStartAction('modifyProject', 'Project selected/opened from SWE Project Manager.'));
  document.getElementById('importProjectArchiveBtn').addEventListener('click', () => runStartAction('importProjectArchive', 'Project archive imported.'));

  document.querySelectorAll('.nav-item').forEach(btn => btn.addEventListener('click', () => showSection(btn.dataset.section)));
  document.getElementById('backToStartBtn').addEventListener('click', backToStart);
  document.getElementById('projectForm').addEventListener('submit', event => saveProject(event).catch(err => showToast(err.message)));

  document.getElementById('openAddMacroBtn').addEventListener('click', () => openMacroModal().catch(err => showToast(err.message)));
  document.getElementById('editMacroBtn').addEventListener('click', () => openEditMacroModal().catch(err => showToast(err.message)));
  document.getElementById('closeMacroModal').addEventListener('click', closeMacroModal);
  document.getElementById('cancelMacroBtn').addEventListener('click', closeMacroModal);
  document.getElementById('macroForm').addEventListener('submit', event => saveMacro(event).catch(err => showToast(err.message)));
  document.getElementById('selectMacroBtn').addEventListener('click', () => selectMacroFromLibrary().catch(err => showToast(err.message)));
  document.getElementById('modalFileType').addEventListener('change', renderPageOptions);
  document.getElementById('insertNewPage').addEventListener('change', () => setPageMode('new'));
  document.getElementById('insertExistingPage').addEventListener('change', () => setPageMode('existing'));
  document.getElementById('modalExistingPage').addEventListener('change', () => {
    syncSelectedPageDescription();
    recalculateModalPlacement();
  });
  document.getElementById('manualPositionToggle').addEventListener('change', () => {
    updateManualPositionFields();
    recalculateModalPlacement();
  });
  document.getElementById('modalMacroId').addEventListener('change', recalculateModalPlacement);
  document.getElementById('modalMacroName').addEventListener('change', recalculateModalPlacement);
  document.getElementById('modalPositionX').addEventListener('input', recalculateModalPlacement);
  document.getElementById('modalPositionY').addEventListener('input', recalculateModalPlacement);
  document.getElementById('modalQuantity').addEventListener('input', () => {
    updateInsertionModeFields();
    recalculateModalPlacement();
  });

  document.getElementById('duplicateBtn').addEventListener('click', () => duplicateSelected().catch(err => showToast(err.message)));
  document.getElementById('removeSelectedBtn').addEventListener('click', () => removeSelected().catch(err => showToast(err.message)));
  document.getElementById('filterInput').addEventListener('input', () => {
    renderMacroList();
  });
  document.getElementById('selectAllCircuits').addEventListener('change', event => {
    state.selectedIds.clear();
    if (event.target.checked) {
      state.circuits.forEach(c => state.selectedIds.add(String(getValue(c, 'Id'))));
    }
    renderMacroList();
    renderCircuitTable();
  });

  document.getElementById('previewExcelBtn').addEventListener('click', () => previewExcelAutomation().catch(err => showToast(err.message)));
  document.getElementById('importBtn').addEventListener('click', () => importToSwe().catch(err => showToast(err.message)));
  document.getElementById('configurationsForm').addEventListener('submit', event => saveConfigurations(event).catch(err => showToast(err.message)));
  document.getElementById('validateConfigurationsBtn').addEventListener('click', () => validateConfigurations().catch(err => showToast(err.message)));
  document.getElementById('configUseCustomUsableArea').addEventListener('change', () => {
    if (document.getElementById('configUseCustomUsableArea').checked) {
      document.getElementById('configUseFullPageAutomatically').checked = false;
    }
    updateCustomAreaFields();
  });
  document.getElementById('configUseFullPageAutomatically').addEventListener('change', () => {
    if (document.getElementById('configUseFullPageAutomatically').checked) {
      document.getElementById('configUseCustomUsableArea').checked = false;
      updateCustomAreaFields();
    }
  });
}

bindEvents();
autoDetectActiveProject();
