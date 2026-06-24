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
  currentMacroVariables: [],
  currentComponentSlots: [],
  manufacturerPartsAnalysisIncomplete: false,
  manufacturerPartsAnalysisMessage: '',
  currentMacroAnalysis: null,
  pageLayoutPreview: null,
  busWireAlignment: null,
  projectRstSqlBusAudit: null,
  sqlPlacementDiagnostic: null,
  sqlAnchorCalibration: null,
  appliedBusWireAlignment: null,
  placementMode: 'auto',
  sqlPlacementOffsetX: 0,
  sqlPlacementOffsetY: 0,
  sqlQuantityOverflowMode: 'split-to-next-page',
  sqlQuantityOverflowTargetPageMark: 0,
  overflowHandlingMode: 'current',
  selectedPageLayoutPreviewPlan: [],
  selectedPlacementPlanVersion: '',
  selectedPlacementPlanGeneratedAt: '',
  partPickerSlotKey: null,
  previewDiagnostics: new Map(),
  previewResults: new Map(),
  partLibrary: {
    page: 1,
    pageSize: 30,
    totalCount: 0,
    lastItems: [],
    facetsLoaded: false,
    debounceTimer: null
  },
  groupManufacturerSymbols: false
};

const PREVIEW_DEBUG_MODE = false;
const API_DEBUG_MODE = false;
const PAGE_LAYOUT_DEBUG_MODE = false;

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
  renderSqlOverflowTargetPageOptions();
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
  const pending = pendingCircuits().length;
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

function getImportStatus(circuit) {
  const value = getValue(circuit, 'ImportStatus', getValue(circuit, 'importStatus', 'Pending'));
  if (String(value || '').toLowerCase() === 'imported') return 'Imported';
  if (String(value || '').toLowerCase() === 'skipped') return 'Skipped';
  if (String(value || '').toLowerCase() === 'error') return 'Error';
  return 'Pending';
}

function isPendingCircuit(circuit) {
  return getImportStatus(circuit) === 'Pending';
}

function pendingCircuits() {
  return state.circuits.filter(isPendingCircuit);
}

function renderMacroList() {
  const list = document.getElementById('macroList');
  const rows = filteredCircuits().filter(isPendingCircuit);

  if (!rows.length) {
    list.innerHTML = '<div class="empty-card">No pending macros to import. Imported macros are available in Circuit List and Page List.</div>';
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
          <strong>${escapeHtml(macroName)} <em class="status-pill pending">Pending</em></strong>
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
    body.innerHTML = '<tr><td colspan="6" class="empty">No circuits configured.</td></tr>';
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
        <td><em class="status-pill ${getImportStatus(c).toLowerCase()}">${escapeHtml(getImportStatus(c))}</em></td>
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
          ${macros.map(m => `<li><b>${escapeHtml(getValue(m, 'circuit', ''))}</b><span>${escapeHtml(getValue(m, 'macroName', ''))} <em class="status-pill ${getImportStatus(m).toLowerCase()}">${escapeHtml(getImportStatus(m))}</em></span></li>`).join('')}
        </ul>
      </article>`;
  }).join('');
}

function updateSelectionCount() {
  document.getElementById('selectionCount').textContent = `${state.selectedIds.size} selected`;
  const all = document.getElementById('selectAllCircuits');
  const pendingIds = pendingCircuits().map(c => String(getValue(c, 'Id')));
  all.checked = pendingIds.length > 0 && pendingIds.every(id => state.selectedIds.has(id));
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

function cleanTextFromMarkup(value) {
  let text = String(value ?? '');
  if (!text) return '';
  const textarea = document.createElement('textarea');
  textarea.innerHTML = text;
  text = textarea.value;
  text = text
    .replace(/<\s*br\s*\/?>/gi, '\n')
    .replace(/<\s*\/p\s*>/gi, '\n')
    .replace(/<[^>]*>/g, '')
    .replace(/\r\n/g, '\n')
    .replace(/[ \t]+\n/g, '\n')
    .replace(/\n{3,}/g, '\n\n')
    .trim();
  return text;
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
  setInputValue('configDefaultSchematicTitleBlock', getValue(configurations, 'DefaultSchematicTitleBlock', getValue(configurations, 'defaultSchematicTitleBlock', '')));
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
    defaultSchematicTitleBlock: document.getElementById('configDefaultSchematicTitleBlock').value.trim(),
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

async function validateTitleBlock() {
  const validation = await send('validateUserConfigurations', collectConfigurations());
  renderConfigurationValidation(validation);
  const found = getValue(validation, 'TitleBlockFound', getValue(validation, 'titleBlockFound', false)) === true;
  showToast(found ? 'Title block found.' : 'Title block not found.');
}

function renderConfigurationValidation(validation) {
  const appStatus = document.getElementById('applicationDataFolderStatus');
  const macroStatus = document.getElementById('macroFolderStatus');
  const titleBlockStatus = document.getElementById('titleBlockStatus');
  if (!appStatus || !macroStatus) return;
  if (!validation) {
    appStatus.textContent = 'Application Data Folder: not validated';
    macroStatus.textContent = 'Macro Folder: not validated';
    if (titleBlockStatus) titleBlockStatus.textContent = 'Title block: not validated';
    appStatus.className = '';
    macroStatus.className = '';
    if (titleBlockStatus) titleBlockStatus.className = '';
    return;
  }

  const folderFound = getValue(validation, 'ApplicationDataFolderFound', false) === true;
  const macroRootFound = getValue(validation, 'MacroRootFound', false) === true;
  const titleBlockFound = getValue(validation, 'TitleBlockFound', getValue(validation, 'titleBlockFound', false)) === true;
  const titleBlockPath = getValue(validation, 'TitleBlockPath', getValue(validation, 'titleBlockPath', ''));
  const testedTitleBlockPaths = getValue(validation, 'TestedTitleBlockPaths', getValue(validation, 'testedTitleBlockPaths', []));
  appStatus.textContent = folderFound ? 'Application Data Folder OK' : 'Application Data Folder not found';
  macroStatus.textContent = macroRootFound ? 'Macro Folder OK' : 'Macro folder not found';
  if (titleBlockStatus) {
    if (titleBlockFound) {
      titleBlockStatus.textContent = `Title block found: ${titleBlockPath}`;
    } else {
      const tested = Array.isArray(testedTitleBlockPaths) && testedTitleBlockPaths.length
        ? ` Tested: ${testedTitleBlockPaths.join(' | ')}`
        : '';
      titleBlockStatus.textContent = `Title block not found.${tested} Configure an existing file in {ApplicationDataFolder}\\TitleBlock.`;
    }
  }
  appStatus.className = folderFound ? 'ok' : 'error';
  macroStatus.className = macroRootFound ? 'ok' : 'warn';
  if (titleBlockStatus) titleBlockStatus.className = titleBlockFound ? 'ok' : 'warn';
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
  const placementMode = mode === 'edit' && strategy === 'sql-bus-alignment' ? 'sql-bus-alignment' : (mode === 'edit' && strategy === 'manual' ? 'manual' : 'auto');
  state.placementMode = placementMode;
  document.getElementById('placementModeSelect').value = placementMode === 'manual' ? 'manual' : 'auto';
  const motorStarterBusbarToggle = document.getElementById('motorStarterBusbarToggle');
  if (motorStarterBusbarToggle) motorStarterBusbarToggle.checked = placementMode === 'sql-bus-alignment';
  document.getElementById('manualPositionToggle').checked = placementMode === 'manual';
  document.getElementById('modalPage').value = mode === 'edit' ? getValue(circuit, 'PageMark', '') : '';
  document.getElementById('modalPageDescription').value = mode === 'edit' ? getValue(circuit, 'PageDescription', '') : '';
  document.getElementById('modalPositionX').value = mode === 'edit' ? getValue(circuit, 'PositionX', 20) : 20;
  document.getElementById('modalPositionY').value = mode === 'edit' ? getValue(circuit, 'PositionY', 20) : 20;
  setMacroPlacementInfo('Select a macro to analyze geometry and calculate automatic placement.');
  state.currentMacroAnalysis = null;
  state.pageLayoutPreview = null;
  state.busWireAlignment = null;
  state.appliedBusWireAlignment = null;
  state.sqlPlacementDiagnostic = null;
  state.sqlPlacementOffsetX = mode === 'edit' ? asNumber(getValue(circuit, 'SqlPlacementOffsetX', getValue(circuit, 'sqlPlacementOffsetX', 0)), 0) : 0;
  state.sqlPlacementOffsetY = mode === 'edit' ? asNumber(getValue(circuit, 'SqlPlacementOffsetY', getValue(circuit, 'sqlPlacementOffsetY', 0)), 0) : 0;
  document.getElementById('sqlPlacementOffsetX').value = state.sqlPlacementOffsetX;
  document.getElementById('sqlPlacementOffsetY').value = state.sqlPlacementOffsetY;
  state.sqlQuantityOverflowMode = mode === 'edit' ? (getValue(circuit, 'SqlQuantityOverflowMode', getValue(circuit, 'sqlQuantityOverflowMode', 'split-to-next-page')) || 'split-to-next-page') : 'split-to-next-page';
  state.sqlQuantityOverflowTargetPageMark = mode === 'edit' ? asNumber(getValue(circuit, 'SqlQuantityOverflowTargetPageMark', getValue(circuit, 'sqlQuantityOverflowTargetPageMark', 0)), 0) : 0;
  const overflowSelect = document.getElementById('sqlQuantityOverflowMode');
  if (overflowSelect) overflowSelect.value = state.sqlQuantityOverflowMode;
  state.overflowHandlingMode = getValue(circuit, 'OverflowHandlingMode', getValue(circuit, 'overflowHandlingMode', 'current')) || 'current';
  state.selectedPageLayoutPreviewPlan = getValue(circuit, 'SelectedPlacementPlan', getValue(circuit, 'selectedPlacementPlan', [])) || [];
  state.selectedPlacementPlanVersion = getValue(circuit, 'SelectedPlacementPlanVersion', getValue(circuit, 'selectedPlacementPlanVersion', '')) || '';
  state.selectedPlacementPlanGeneratedAt = getValue(circuit, 'SelectedPlacementPlanGeneratedAt', getValue(circuit, 'selectedPlacementPlanGeneratedAt', '')) || '';
  renderPageLayoutPreview(null);
  renderBusWireAlignment(null);
  renderSqlPlacementDiagnostic(null);
  renderMotorStarterPlanSummary();
  resetMacroVariables(mode === 'edit' ? getValue(circuit, 'MacroVariables', getValue(circuit, 'macroVariables', [])) : []);
  await loadProjectPages();
  renderSqlOverflowTargetPageOptions();
  updateSqlOverflowFields();
  if (mode === 'edit') {
    selectExistingProjectPage(getValue(circuit, 'PageMark', ''));
  }
  updatePageModeFields();
  updateInsertionModeFields();
  updatePlacementModeFields();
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

function selectExistingProjectPage(pageMark) {
  const select = document.getElementById('modalExistingPage');
  const value = String(pageMark || '');
  if (!value || !select) return;
  const option = Array.from(select.options).find(item => String(item.value) === value);
  if (option) {
    select.value = value;
    syncSelectedPageDescription();
    return;
  }

  const fallback = document.createElement('option');
  fallback.value = value;
  fallback.dataset.description = document.getElementById('modalPageDescription').value || '';
  fallback.textContent = `Current page (${value})`;
  select.appendChild(fallback);
  select.value = value;
  syncSelectedPageDescription();
  renderSqlOverflowTargetPageOptions();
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
    const description = getValue(page, 'description', '');
    const label = getValue(page, 'label', description ? `${description} (${mark})` : mark);
    return `<option value="${escapeHtml(mark)}" data-description="${escapeHtml(description)}">${escapeHtml(label)}</option>`;
  }).join('');
  syncSelectedPageDescription();
}


function renderSqlOverflowTargetPageOptions() {
  const select = document.getElementById('sqlQuantityOverflowTargetPage');
  if (!select) return;
  const fileType = asNumber(document.getElementById('modalFileType')?.value, 0);
  const currentPageMark = asNumber(document.getElementById('modalExistingPage')?.value || document.getElementById('modalPage')?.value, 0);
  const pages = (state.projectPages || [])
    .filter(page => asNumber(getValue(page, 'fileType', getValue(page, 'FileType', 0)), 0) === fileType)
    .filter(page => asNumber(getValue(page, 'mark', getValue(page, 'Mark', 0)), 0) > 0)
    .filter(page => asNumber(getValue(page, 'mark', getValue(page, 'Mark', 0)), 0) !== currentPageMark)
    .sort((a, b) => asNumber(getValue(a, 'mark', getValue(a, 'Mark', 0)), 0) - asNumber(getValue(b, 'mark', getValue(b, 'Mark', 0)), 0));

  if (!pages.length) {
    select.innerHTML = '<option value="">No other project page found</option>';
    return;
  }

  select.innerHTML = pages.map(page => {
    const mark = getValue(page, 'mark', getValue(page, 'Mark', ''));
    const tag = getValue(page, 'tag', getValue(page, 'Tag', ''));
    const description = getValue(page, 'description', getValue(page, 'Description', ''));
    const label = description ? `${description} (${mark})` : `Page ${mark}`;
    return `<option value="${escapeHtml(mark)}" data-tag="${escapeHtml(tag)}" data-description="${escapeHtml(description)}">${escapeHtml(label)}</option>`;
  }).join('');

  const selected = asNumber(state.sqlQuantityOverflowTargetPageMark, 0);
  if (selected > 0 && Array.from(select.options).some(option => asNumber(option.value, 0) === selected)) {
    select.value = String(selected);
  }
}

function updateSqlOverflowFields() {
  const modeSelect = document.getElementById('sqlQuantityOverflowMode');
  const targetField = document.querySelector('.sql-overflow-target-field');
  if (!modeSelect || !targetField) return;
  const mode = modeSelect.value || 'split-to-next-page';
  state.sqlQuantityOverflowMode = mode;
  targetField.hidden = true;
  if (mode === 'split-to-selected-page') {
    renderSqlOverflowTargetPageOptions();
  }
}

function getSqlOverflowTargetPagePayload() {
  const mode = document.getElementById('sqlQuantityOverflowMode')?.value || 'split-to-next-page';
  const selectedPage = getSelectedProjectPage();
  const currentMark = asNumber(getValue(selectedPage, 'mark', getValue(selectedPage, 'Mark', document.getElementById('modalExistingPage')?.value || document.getElementById('modalPage')?.value || 0)), 0);
  let targetOption = null;
  let targetMark = 0;

  if (mode === 'split-to-selected-page') {
    const targetSelect = document.getElementById('sqlQuantityOverflowTargetPage');
    targetOption = targetSelect && targetSelect.selectedIndex >= 0 ? targetSelect.options[targetSelect.selectedIndex] : null;
    targetMark = asNumber(targetSelect?.value, 0);
  } else if (mode === 'split-to-next-page') {
    const fileType = asNumber(document.getElementById('modalFileType')?.value, 0);
    const nextPage = (state.projectPages || [])
      .filter(page => asNumber(getValue(page, 'fileType', getValue(page, 'FileType', 0)), 0) === fileType)
      .filter(page => asNumber(getValue(page, 'mark', getValue(page, 'Mark', 0)), 0) > currentMark)
      .sort((a, b) => asNumber(getValue(a, 'mark', getValue(a, 'Mark', 0)), 0) - asNumber(getValue(b, 'mark', getValue(b, 'Mark', 0)), 0))[0];
    if (nextPage) {
      targetMark = asNumber(getValue(nextPage, 'mark', getValue(nextPage, 'Mark', 0)), 0);
      return {
        mode,
        targetPageMark: targetMark,
        targetPageTag: getValue(nextPage, 'tag', getValue(nextPage, 'Tag', '')),
        targetPageDescription: getValue(nextPage, 'description', getValue(nextPage, 'Description', ''))
      };
    }
    targetMark = currentMark > 0 ? currentMark + 1 : 0;
  }

  return {
    mode,
    targetPageMark: targetMark,
    targetPageTag: targetOption ? (targetOption.dataset.tag || '') : '',
    targetPageDescription: targetOption ? (targetOption.dataset.description || '') : ''
  };
}

function updatePageModeFields() {
  const mode = getPageMode();
  const isNew = mode === 'new';
  document.getElementById('existingPageField').hidden = isNew;
  document.getElementById('newPageMarkField').hidden = true;
  document.getElementById('pageDescriptionField').hidden = !isNew;
  updatePageModeSegmentedControl();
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

function updatePageModeSegmentedControl() {
  const mode = getPageMode();
  document.querySelectorAll('[data-page-mode]').forEach(button => {
    const active = button.dataset.pageMode === mode;
    button.classList.toggle('active', active);
    button.setAttribute('aria-pressed', active ? 'true' : 'false');
  });
}

function getInsertionMode() {
  return Math.max(1, Math.floor(asNumber(document.getElementById('modalQuantity').value, 1))) > 1 ? 'replicate' : 'single';
}

function setInsertionMode(mode) {
  updateInsertionModeFields();
}

function updateInsertionModeFields() {
  const replicate = getInsertionMode() === 'replicate';
  if (replicate && getPlacementMode() === 'manual') {
    document.getElementById('manualPositionToggle').checked = false;
    document.getElementById('placementModeSelect').value = 'auto';
  }
  updatePlacementModeFields();
}

function syncSelectedPageDescription() {
  const select = document.getElementById('modalExistingPage');
  const selected = select.options[select.selectedIndex];
  document.getElementById('modalPage').value = select.value || '';
  if (getPageMode() === 'existing') {
    document.getElementById('modalPageDescription').value = selected ? (selected.dataset.description || '') : '';
  }
  renderSqlOverflowTargetPageOptions();
}

function getPlacementMode() {
  const motorStarterBusbarToggle = document.getElementById('motorStarterBusbarToggle');
  if (motorStarterBusbarToggle && motorStarterBusbarToggle.checked) return 'sql-bus-alignment';
  const select = document.getElementById('placementModeSelect');
  if (select && select.value) return select.value;
  return document.getElementById('manualPositionToggle').checked ? 'manual' : 'auto';
}

function setPlacementMode(mode) {
  const normalized = mode === 'sql-bus-alignment' || mode === 'manual' ? mode : 'auto';
  state.placementMode = normalized;
  const select = document.getElementById('placementModeSelect');
  if (select) select.value = normalized === 'manual' ? 'manual' : 'auto';
  const motorStarterBusbarToggle = document.getElementById('motorStarterBusbarToggle');
  if (motorStarterBusbarToggle) motorStarterBusbarToggle.checked = normalized === 'sql-bus-alignment';
  document.getElementById('manualPositionToggle').checked = normalized === 'manual';
  updatePlacementModeFields();
  recalculateModalPlacement();
}

function updateManualPositionFields() {
  updatePlacementModeFields();
}

function updatePlacementModeFields() {
  const mode = getPlacementMode();
  const manual = mode === 'manual';
  const sql = mode === 'sql-bus-alignment';
  state.placementMode = mode;
  const select = document.getElementById('placementModeSelect');
  if (select) select.value = manual ? 'manual' : 'auto';
  const motorStarterBusbarToggle = document.getElementById('motorStarterBusbarToggle');
  if (motorStarterBusbarToggle) motorStarterBusbarToggle.checked = sql;
  const motorStarterToggleCard = motorStarterBusbarToggle ? motorStarterBusbarToggle.closest('.motor-starter-toggle') : null;
  if (motorStarterToggleCard) motorStarterToggleCard.classList.toggle('active', sql);
  document.getElementById('manualPositionToggle').checked = manual;
  document.querySelectorAll('.manual-position-field').forEach(field => {
    field.hidden = !manual;
  });
  document.querySelectorAll('.sql-placement-field').forEach(field => {
    field.hidden = !sql || field.classList.contains('sql-overflow-internal');
  });
  updateSqlOverflowFields();
  if (!sql) {
    renderSqlPlacementDiagnostic(null);
  }
  renderMotorStarterPlanSummary();
}

function setMacroPlacementInfo(message, kind = '') {
  const info = document.getElementById('macroPlacementInfo');
  if (!info) return;
  const status = kind === 'warn' ? 'Warning' : (kind === 'error' ? 'Error' : '');
  info.innerHTML = status
    ? buildSmartPlacementSummaryHtml(status, kind, message)
    : escapeHtml(message);
  info.className = `muted smart-placement-summary ${kind}`.trim();
  const debug = document.getElementById('macroPlacementDebugInfo');
  if (debug) debug.innerHTML = '';
}

function renderPlacementInfo(summaryLines, detailLines = [], kind = '') {
  const info = document.getElementById('macroPlacementInfo');
  if (!info) return;
  const debug = document.getElementById('macroPlacementDebugInfo');
  const summary = (summaryLines || []).filter(Boolean);
  const details = (detailLines || []).filter(Boolean);
  const status = summary.length ? normalizeSmartPlacementStatus(summary[0], kind) : normalizeSmartPlacementStatus('', kind);
  const userMessage = summary.length > 1 ? summary.slice(1).join(' ') : defaultSmartPlacementMessage(status);
  info.className = `muted smart-placement-summary ${kind}`.trim();
  info.innerHTML = buildSmartPlacementSummaryHtml(status, kind, userMessage);
  if (debug) {
    debug.innerHTML = details.length ? `
      <details class="placement-details">
        <summary>Show technical details</summary>
        <pre>${escapeHtml(details.join('\n'))}</pre>
      </details>` : '';
  }
}

function normalizeSmartPlacementStatus(text, kind) {
  if (kind === 'error') return 'Error';
  if (kind === 'warn' || /warning|unavailable|fallback|legacy/i.test(text || '')) return 'Warning';
  if (/blocked|failed|error/i.test(text || '')) return 'Error';
  return 'OK';
}

function defaultSmartPlacementMessage(status) {
  if (status === 'OK') return 'Geometry analyzed. Automatic placement is ready.';
  if (status === 'Warning') return 'Geometry could not be fully analyzed. The fallback placement method will be used.';
  return 'Placement could not be prepared. Review the technical details.';
}

function buildSmartPlacementSummaryHtml(status, kind, message) {
  return `
    <div class="placement-summary">
      <em class="${statusPillClass(status)}">${escapeHtml(status)}</em>
      <span class="placement-message">${escapeHtml(message || defaultSmartPlacementMessage(status))}</span>
    </div>`;
}

function statusPillClass(status) {
  const normalized = String(status || '').toLowerCase();
  if (normalized === 'ok') return 'status-pill status-ok';
  if (normalized === 'blocked') return 'status-pill status-blocked';
  if (normalized === 'error') return 'status-pill status-error';
  if (normalized === 'warning') return 'status-pill status-warning';
  return 'status-pill';
}

function recalculateModalPlacement() {
  const macroId = asNumber(document.getElementById('modalMacroId').value, 0);
  const macroName = document.getElementById('modalMacroName').value;
  if (macroId > 0 && macroName) {
    analyzeSelectedMacro(macroId, macroName).catch(err => showToast(err.message));
  }
}

function isCurrentMacroAnalysisValid(analysis = state.currentMacroAnalysis) {
  const currentMacroId = asNumber(document.getElementById('modalMacroId')?.value, 0);
  if (!analysis || getValue(analysis, 'success', false) !== true) {
    console.debug('[EXA Preview Debug] isCurrentMacroAnalysisValid', {
      modalMacroId: currentMacroId,
      analysisMacroId: state.currentMacroAnalysis?.macroId,
      analysisSuccess: state.currentMacroAnalysis?.success,
      analysis: state.currentMacroAnalysis,
      valid: false
    });
    return false;
  }
  const analysisMacroId = asNumber(getValue(analysis, 'macroId', getValue(analysis, 'MacroId', currentMacroId)), currentMacroId);
  const valid = currentMacroId > 0 && analysisMacroId === currentMacroId;
  console.debug('[EXA Preview Debug] isCurrentMacroAnalysisValid', {
    modalMacroId: currentMacroId,
    analysisMacroId: state.currentMacroAnalysis?.macroId,
    analysisSuccess: state.currentMacroAnalysis?.success,
    analysis: state.currentMacroAnalysis,
    valid
  });
  return valid;
}

async function ensureCurrentMacroAnalysis() {
  const modalMacroId = document.getElementById('modalMacroId')?.value;
  const modalMacroName = document.getElementById('modalMacroName')?.value || '';
  console.debug('[EXA Preview Debug] ensureCurrentMacroAnalysis start', {
    modalMacroId,
    modalMacroName,
    hasValidAnalysis: isCurrentMacroAnalysisValid()
  });
  if (isCurrentMacroAnalysisValid()) {
    return state.currentMacroAnalysis;
  }

  const macroId = asNumber(modalMacroId, 0);
  const macroName = modalMacroName;
  if (macroId <= 0 || !macroName) {
    return null;
  }

  const result = await analyzeSelectedMacro(macroId, macroName, { generatePreview: false });
  console.debug('[EXA Preview Debug] ensureCurrentMacroAnalysis after analyzeSelectedMacro', {
    result,
    currentMacroAnalysis: state.currentMacroAnalysis
  });
  return result;
}

async function analyzeSelectedMacro(macroId, macroName, options = {}) {
  console.debug('[EXA Preview Debug] analyzeSelectedMacro request', {
    macroId,
    macroName,
    options
  });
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
    console.debug('[EXA Preview Debug] analyzeSelectedMacro response', result);
    state.currentMacroAnalysis = result;
    console.debug('[EXA Preview Debug] analyzeSelectedMacro saved state', {
      currentMacroAnalysis: state.currentMacroAnalysis,
      selectedPlacementPlan: state.selectedPlacementPlan
    });
    renderMacroAnalysis(result);
    if (options.generatePreview !== false) {
      generatePageLayoutPreviewFromCurrentAnalysis(false).catch(err => {
        renderPageLayoutPreview({
          success: false,
          message: err.message || 'Page layout preview failed.',
          warnings: [err.message || 'Page layout preview failed.']
        });
      });
    }
    return result;
  } catch (err) {
    state.currentMacroAnalysis = null;
    renderPageLayoutPreview(null);
    renderPlacementInfo(
      ['Status: Warning', 'Geometry could not be fully analyzed. The fallback placement method will be used.'],
      [`Smart placement unavailable. Legacy grid will be used. ${err.message}`],
      'warn');
    return null;
  }
}

function renderMacroAnalysis(result) {
  const success = getValue(result, 'success', false) === true;
  const message = getValue(result, 'message', '');
  const warnings = getValue(result, 'warnings', []);
  if (!success) {
    const warningText = Array.isArray(warnings) && warnings.length ? ` ${warnings.join(' ')}` : '';
    renderPlacementInfo(
      ['Status: Warning', 'Geometry could not be fully analyzed. The fallback placement method will be used.'],
      [`Smart placement unavailable. Legacy grid will be used. ${message}${warningText}`],
      'warn');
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

  const compactLines = [
    'Status: OK',
    `Automatic placement is ready for page ${pageMark}.`
  ];
  const detailLines = [
    `Predicted position: X=${formatNumber(positionX)}, Y=${formatNumber(positionY)}`,
    `Size: ${formatNumber(width)} x ${formatNumber(height)} | Source: ${source}${fromCache ? ' | cache' : ''}`,
    `Insertion base: ${getValue(insertionBase, 'isKnown', getValue(insertionBase, 'IsKnown', false)) ? `${formatNumber(getValue(insertionBase, 'x', getValue(insertionBase, 'X', 0)))}, ${formatNumber(getValue(insertionBase, 'y', getValue(insertionBase, 'Y', 0)))}` : 'unknown'}`,
    `Offset center: ${getValue(offset, 'isKnown', getValue(offset, 'IsKnown', false)) ? `${formatNumber(getValue(offset, 'centerX', getValue(offset, 'CenterX', 0)))}, ${formatNumber(getValue(offset, 'centerY', getValue(offset, 'CenterY', 0)))}` : 'approximate'}`,
    `Category: ${category} | Strategy: ${strategy}`,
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
    compactLines.push(`Quantity: ${requested} | Fits: ${fitted}`);
    if (fitted < requested) {
      compactLines.push('Warning: not all copies fit on the selected page.');
    }
    detailLines.push(`Grid preview: ${columns} columns x ${rows} rows | Gap X=${formatNumber(gapX)}, Y=${formatNumber(gapY)}`);
  }
  if (Array.isArray(warnings) && warnings.length) {
    compactLines.push(`Warning: ${warnings[0]}`);
    detailLines.push(`Warnings: ${warnings.join(' | ')}`);
  }
  const placementWarnings = getValue(placement, 'warnings', []);
  if (Array.isArray(placementWarnings) && placementWarnings.length) {
    compactLines.push(`Warning: ${placementWarnings[0]}`);
    detailLines.push(`Placement warnings: ${placementWarnings.join(' | ')}`);
  }
  const hasWarnings = compactLines.some(line => /^Warning:/i.test(line));
  if (hasWarnings) {
    compactLines[0] = 'Status: Warning';
  }
  renderPlacementInfo(compactLines, detailLines, hasWarnings ? 'warn' : 'ok');
}

async function generatePageLayoutPreviewFromCurrentAnalysis(showToastOnSuccess = true) {
  console.debug('[EXA Preview Debug] generatePageLayoutPreviewFromCurrentAnalysis start', {
    beforeEnsure: state.currentMacroAnalysis,
    modalMacroId: document.getElementById('modalMacroId')?.value
  });
  const ensuredAnalysis = await ensureCurrentMacroAnalysis();
  console.debug('[EXA Preview Debug] generatePageLayoutPreviewFromCurrentAnalysis after ensure', {
    ensuredAnalysis,
    currentMacroAnalysis: state.currentMacroAnalysis
  });
  if (!isCurrentMacroAnalysisValid(ensuredAnalysis)) {
    renderPageLayoutPreview({
      success: false,
      message: 'Preview not available',
      warnings: ['Analyze macro geometry before generating page layout preview.']
    });
    return null;
  }

  renderPageLayoutPreview({
    success: false,
    message: 'Generating page layout preview...',
    warnings: []
  });
  const request = buildPageLayoutPreviewPayload(ensuredAnalysis);
  console.debug('[EXA Preview Debug] page layout preview request', request);
  const result = await send('generatePageLayoutPreview', request);
  console.debug('[EXA Preview Debug] page layout preview result', result);
  state.pageLayoutPreview = result;
  persistSelectedPageLayoutPreviewPlan(result, request);
  renderPageLayoutPreview(result);
  if (showToastOnSuccess) {
    showToast(getValue(result, 'message', getValue(result, 'Message', 'Page layout preview generated.')));
  }
  return result;
}

function buildPageLayoutPreviewPayload(analysis) {
  const geometry = getValue(analysis, 'geometry', {});
  const placement = getValue(analysis, 'placementHint', {});
  const pageLayout = getValue(analysis, 'pageLayout', {});
  const replicationPlan = getValue(analysis, 'replicationPlan', null);
  const offset = getValue(analysis, 'offsetFromInsertion', {});
  const insertionBase = getValue(analysis, 'insertionBase', {});
  const usableArea = getValue(placement, 'usableArea', {});
  const macroId = asNumber(document.getElementById('modalMacroId')?.value, getValue(analysis, 'macroId', 0));
  const macroName = document.getElementById('modalMacroName')?.value || getValue(geometry, 'MacroName', getValue(geometry, 'macroName', ''));
  const macroDisplayName = document.getElementById('modalDescription')?.value || macroName;
  const targetPageId = asNumber(getValue(placement, 'pageMark', getValue(placement, 'PageMark', document.getElementById('modalPage')?.value)), 1);
  const quantity = Math.max(1, Math.floor(asNumber(document.getElementById('modalQuantity')?.value, 1)));
  const macroWidth = asNumber(getValue(geometry, 'Width', getValue(geometry, 'width', getValue(pageLayout, 'macroWidth', 0))), 0);
  const macroHeight = asNumber(getValue(geometry, 'Height', getValue(geometry, 'height', getValue(pageLayout, 'macroHeight', 0))), 0);
  const replicationItems = replicationPlan ? getValue(replicationPlan, 'Items', getValue(replicationPlan, 'items', [])) : [];
  const plannedItemCount = Array.isArray(replicationItems) && replicationItems.length ? replicationItems.length : 1;
  const currentRemainingCount = replicationPlan
    ? asNumber(getValue(replicationPlan, 'RemainingQuantity', getValue(replicationPlan, 'remainingQuantity', Math.max(0, quantity - plannedItemCount))), Math.max(0, quantity - plannedItemCount))
    : Math.max(0, quantity - 1);
  const context = {
    macroId,
    macroName,
    macroDisplayName,
    targetPageId,
    macroWidth,
    macroHeight,
    quantity,
    offsetMinX: asNumber(getValue(offset, 'minX', getValue(offset, 'MinX', 0)), 0),
    offsetMinY: asNumber(getValue(offset, 'minY', getValue(offset, 'MinY', 0)), 0),
    offsetMaxX: asNumber(getValue(offset, 'maxX', getValue(offset, 'MaxX', macroWidth)), macroWidth),
    offsetMaxY: asNumber(getValue(offset, 'maxY', getValue(offset, 'MaxY', macroHeight)), macroHeight),
    usableMinX: asNumber(getValue(usableArea, 'MinX', getValue(usableArea, 'minX', getValue(pageLayout, 'minX', 0))), 0),
    usableMinY: asNumber(getValue(usableArea, 'MinY', getValue(usableArea, 'minY', getValue(pageLayout, 'minY', 40))), 40),
    usableMaxX: asNumber(getValue(usableArea, 'MaxX', getValue(usableArea, 'maxX', getValue(pageLayout, 'maxX', 400))), 400),
    usableMaxY: asNumber(getValue(usableArea, 'MaxY', getValue(usableArea, 'maxY', getValue(pageLayout, 'maxY', 280))), 280)
  };
  const currentItems = buildPageLayoutPreviewItems(analysis, context);
  const overflowPlan = buildOverflowPreviewPlan(currentItems, context, currentRemainingCount, state.overflowHandlingMode);
  const selectedPlanVersion = 'page-layout-preview-v2';
  const selectedPlanGeneratedAt = new Date().toISOString();

  return {
    macroId,
    macroName,
    macroDisplayName,
    quantity,
    pageMode: getPageMode(),
    targetPageId,
    targetPageDescription: document.getElementById('modalPageDescription')?.value || '',
    applicationDataFolder: document.getElementById('configApplicationDataFolder')?.value || getValue(state.configurations, 'ApplicationDataFolder', ''),
    defaultSchematicTitleBlock: document.getElementById('configDefaultSchematicTitleBlock')?.value || getValue(state.configurations, 'DefaultSchematicTitleBlock', ''),
    usableMinX: context.usableMinX,
    usableMinY: context.usableMinY,
    usableMaxX: context.usableMaxX,
    usableMaxY: context.usableMaxY,
    placementStrategy: getValue(placement, 'strategy', getValue(placement, 'Strategy', '')),
    requestedQuantity: replicationPlan ? asNumber(getValue(replicationPlan, 'RequestedQuantity', getValue(replicationPlan, 'requestedQuantity', quantity)), quantity) : quantity,
    plannedItemCount: overflowPlan.plannedItemCount,
    selectedPageItemCount: overflowPlan.selectedPageItemCount,
    remainingCount: overflowPlan.remainingCount,
    pageCount: overflowPlan.pageCount,
    overflowHandlingMode: overflowPlan.mode,
    currentFitsCount: plannedItemCount,
    currentRemainingCount: currentRemainingCount,
    previewPlannedCount: overflowPlan.plannedItemCount,
    previewPageCount: overflowPlan.pageCount,
    minSpacingX: overflowPlan.minSpacingX,
    minSpacingY: overflowPlan.minSpacingY,
    adjustedSpacingX: overflowPlan.adjustedSpacingX,
    adjustedSpacingY: overflowPlan.adjustedSpacingY,
    adjustedGridRows: overflowPlan.adjustedGridRows,
    adjustedGridColumns: overflowPlan.adjustedGridColumns,
    overlapDetected: overflowPlan.overlapDetected,
    outsideUsableAreaCount: overflowPlan.outsideUsableAreaCount,
    couldFitAllOnCurrentPage: overflowPlan.couldFitAllOnCurrentPage,
    splitPageCount: overflowPlan.splitPageCount,
    selectedPlanItemCount: overflowPlan.items.length,
    selectedPageCount: overflowPlan.pageCount,
    selectedPlacementPlanVersion: selectedPlanVersion,
    selectedPlacementPlanGeneratedAt: selectedPlanGeneratedAt,
    sourceOfPlacementPlan: overflowPlan.source,
    predictedX: asNumber(getValue(placement, 'positionX', getValue(placement, 'PositionX', 0)), 0),
    predictedY: asNumber(getValue(placement, 'positionY', getValue(placement, 'PositionY', 0)), 0),
    macroWidth,
    macroHeight,
    insertionBaseX: asNumber(getValue(insertionBase, 'x', getValue(insertionBase, 'X', 0)), 0),
    insertionBaseY: asNumber(getValue(insertionBase, 'y', getValue(insertionBase, 'Y', 0)), 0),
    offsetCenterX: asNumber(getValue(offset, 'centerX', getValue(offset, 'CenterX', macroWidth / 2)), macroWidth / 2),
    offsetCenterY: asNumber(getValue(offset, 'centerY', getValue(offset, 'CenterY', macroHeight / 2)), macroHeight / 2),
    offsetMinX: context.offsetMinX,
    offsetMinY: context.offsetMinY,
    offsetMaxX: context.offsetMaxX,
    offsetMaxY: context.offsetMaxY,
    items: overflowPlan.items
  };
}

function buildPageLayoutPreviewItems(analysis, context) {
  const replicationPlan = getValue(analysis, 'replicationPlan', null);
  const planItems = replicationPlan ? getValue(replicationPlan, 'Items', getValue(replicationPlan, 'items', [])) : [];
  const placement = getValue(analysis, 'placementHint', {});
  const predicted = getValue(placement, 'predictedBoundingBox', {});
  if (Array.isArray(planItems) && planItems.length) {
    return planItems.map((item, index) => ({
      macroId: context.macroId,
      macroName: context.macroName,
      displayName: context.macroDisplayName,
      quantityIndex: asNumber(getValue(item, 'Index', getValue(item, 'index', index + 1)), index + 1),
      pageNumber: context.targetPageId,
      pageId: context.targetPageId,
      x: asNumber(getValue(item, 'InsertX', getValue(item, 'insertX', 0)), 0),
      y: asNumber(getValue(item, 'InsertY', getValue(item, 'insertY', 0)), 0),
      width: context.macroWidth,
      height: context.macroHeight,
      bboxMinX: asNumber(getValue(item, 'PredictedMinX', getValue(item, 'predictedMinX', 0)), 0),
      bboxMinY: asNumber(getValue(item, 'PredictedMinY', getValue(item, 'predictedMinY', 0)), 0),
      bboxMaxX: asNumber(getValue(item, 'PredictedMaxX', getValue(item, 'predictedMaxX', 0)), 0),
      bboxMaxY: asNumber(getValue(item, 'PredictedMaxY', getValue(item, 'predictedMaxY', 0)), 0),
      label: `${context.macroDisplayName || context.macroName} #${index + 1}`,
      source: 'SmartPlacementEngine.Plan.Items'
    }));
  }


  const manualToggle = document.getElementById('manualPositionToggle');
  if (getPlacementMode() === 'sql-bus-alignment' && state.sqlPlacementDiagnostic) {
    const sql = state.sqlPlacementDiagnostic;
    const sqlX = asNumber(getValue(sql, 'positionX', getValue(sql, 'PositionX', 0)), 0);
    const sqlY = asNumber(getValue(sql, 'positionY', getValue(sql, 'PositionY', 0)), 0);
    if (getValue(sql, 'success', getValue(sql, 'Success', false)) === true) {
      const quantityPlan = getValue(sql, 'quantityPlan', getValue(sql, 'QuantityPlan', [])) || [];
      if (Array.isArray(quantityPlan) && quantityPlan.length) {
        return quantityPlan.map((item, index) => {
          const itemX = asNumber(getValue(item, 'roundedPositionX', getValue(item, 'RoundedPositionX', getValue(item, 'positionX', getValue(item, 'PositionX', sqlX)))), sqlX);
          const itemY = asNumber(getValue(item, 'roundedPositionY', getValue(item, 'RoundedPositionY', getValue(item, 'positionY', getValue(item, 'PositionY', sqlY)))), sqlY);
          return {
            macroId: context.macroId,
            macroName: context.macroName,
            displayName: context.macroDisplayName,
            quantityIndex: asNumber(getValue(item, 'index', getValue(item, 'Index', index + 1)), index + 1),
            pageNumber: asNumber(getValue(item, 'pageMark', getValue(item, 'PageMark', context.targetPageId)), context.targetPageId),
            pageId: asNumber(getValue(item, 'pageMark', getValue(item, 'PageMark', context.targetPageId)), context.targetPageId),
            x: itemX,
            y: itemY,
            width: context.macroWidth,
            height: context.macroHeight,
            bboxMinX: itemX + context.offsetMinX,
            bboxMinY: itemY + context.offsetMinY,
            bboxMaxX: itemX + context.offsetMaxX,
            bboxMaxY: itemY + context.offsetMaxY,
            label: `${context.macroDisplayName || context.macroName} #${index + 1}`,
            source: 'SQL Server R/S/T busbars quantity plan',
            placementMode: 'sql-bus-alignment',
            drawingMode: 'real-svg'
          };
        });
      }

      return [{
        macroId: context.macroId,
        macroName: context.macroName,
        displayName: context.macroDisplayName,
        quantityIndex: 1,
        pageNumber: context.targetPageId,
        pageId: context.targetPageId,
        x: sqlX,
        y: sqlY,
        width: context.macroWidth,
        height: context.macroHeight,
        bboxMinX: sqlX + context.offsetMinX,
        bboxMinY: sqlY + context.offsetMinY,
        bboxMaxX: sqlX + context.offsetMaxX,
        bboxMaxY: sqlY + context.offsetMaxY,
        label: context.macroDisplayName || context.macroName,
        source: 'SQL Server R/S/T busbars',
        placementMode: 'sql-bus-alignment',
        drawingMode: 'real-svg'
      }];
    }
  }

  if (manualToggle && manualToggle.checked) {
    const manualX = asNumber(document.getElementById('modalPositionX')?.value, asNumber(getValue(placement, 'positionX', getValue(placement, 'PositionX', 0)), 0));
    const manualY = asNumber(document.getElementById('modalPositionY')?.value, asNumber(getValue(placement, 'positionY', getValue(placement, 'PositionY', 0)), 0));
    return [{
      macroId: context.macroId,
      macroName: context.macroName,
      displayName: context.macroDisplayName,
      quantityIndex: 1,
      pageNumber: context.targetPageId,
      pageId: context.targetPageId,
      x: manualX,
      y: manualY,
      width: context.macroWidth,
      height: context.macroHeight,
      bboxMinX: manualX + context.offsetMinX,
      bboxMinY: manualY + context.offsetMinY,
      bboxMaxX: manualX + context.offsetMaxX,
      bboxMaxY: manualY + context.offsetMaxY,
      label: context.macroDisplayName || context.macroName,
      source: state.appliedBusWireAlignment ? 'BusWireAlignmentDiagnosticService.suggestedPlacement' : 'manual-position',
      placementMode: state.appliedBusWireAlignment ? 'bus-alignment' : 'manual',
      drawingMode: 'real-svg'
    }];
  }

  return [{
    macroId: context.macroId,
    macroName: context.macroName,
    displayName: context.macroDisplayName,
    quantityIndex: 1,
    pageNumber: context.targetPageId,
    pageId: context.targetPageId,
    x: asNumber(getValue(placement, 'positionX', getValue(placement, 'PositionX', 0)), 0),
    y: asNumber(getValue(placement, 'positionY', getValue(placement, 'PositionY', 0)), 0),
    width: context.macroWidth,
    height: context.macroHeight,
    bboxMinX: asNumber(getValue(predicted, 'MinX', getValue(predicted, 'minX', 0)), 0),
    bboxMinY: asNumber(getValue(predicted, 'MinY', getValue(predicted, 'minY', 0)), 0),
    bboxMaxX: asNumber(getValue(predicted, 'MaxX', getValue(predicted, 'maxX', 0)), 0),
    bboxMaxY: asNumber(getValue(predicted, 'MaxY', getValue(predicted, 'maxY', 0)), 0),
    label: context.macroDisplayName || context.macroName,
    source: 'AnalyzeMacroGeometry.placementHint'
  }];
}

function persistSelectedPageLayoutPreviewPlan(result, payload) {
  const items = getValue(result, 'items', getValue(result, 'Items', getValue(payload, 'items', []))) || [];
  state.overflowHandlingMode = getValue(result, 'overflowHandlingMode', getValue(result, 'OverflowHandlingMode', getValue(payload, 'overflowHandlingMode', state.overflowHandlingMode || 'current'))) || 'current';
  state.selectedPageLayoutPreviewPlan = normalizeSelectedPlacementPlan(items, state.overflowHandlingMode);
  state.selectedPlacementPlanVersion = getValue(result, 'selectedPlacementPlanVersion', getValue(result, 'SelectedPlacementPlanVersion', getValue(payload, 'selectedPlacementPlanVersion', 'page-layout-preview-v2'))) || 'page-layout-preview-v2';
  state.selectedPlacementPlanGeneratedAt = getValue(result, 'selectedPlacementPlanGeneratedAt', getValue(result, 'SelectedPlacementPlanGeneratedAt', getValue(payload, 'selectedPlacementPlanGeneratedAt', new Date().toISOString()))) || new Date().toISOString();
}

function normalizeSelectedPlacementPlan(items, placementMode) {
  return (Array.isArray(items) ? items : []).map((item, index) => ({
    index: asNumber(getValue(item, 'quantityIndex', getValue(item, 'QuantityIndex', index + 1)), index + 1),
    quantityIndex: asNumber(getValue(item, 'quantityIndex', getValue(item, 'QuantityIndex', index + 1)), index + 1),
    macroId: asNumber(getValue(item, 'macroId', getValue(item, 'MacroId', 0)), 0),
    macroName: getValue(item, 'macroName', getValue(item, 'MacroName', '')),
    pageNumber: asNumber(getValue(item, 'pageNumber', getValue(item, 'PageNumber', 1)), 1),
    pageId: asNumber(getValue(item, 'pageId', getValue(item, 'PageId', 0)), 0),
    x: asNumber(getValue(item, 'x', getValue(item, 'X', 0)), 0),
    y: asNumber(getValue(item, 'y', getValue(item, 'Y', 0)), 0),
    width: asNumber(getValue(item, 'width', getValue(item, 'Width', 0)), 0),
    height: asNumber(getValue(item, 'height', getValue(item, 'Height', 0)), 0),
    bboxMinX: asNumber(getValue(item, 'bboxMinX', getValue(item, 'BboxMinX', 0)), 0),
    bboxMinY: asNumber(getValue(item, 'bboxMinY', getValue(item, 'BboxMinY', 0)), 0),
    bboxMaxX: asNumber(getValue(item, 'bboxMaxX', getValue(item, 'BboxMaxX', 0)), 0),
    bboxMaxY: asNumber(getValue(item, 'bboxMaxY', getValue(item, 'BboxMaxY', 0)), 0),
    fitsUsableArea: getValue(item, 'fitsUsableArea', getValue(item, 'FitsUsableArea', true)) === true,
    source: getValue(item, 'source', getValue(item, 'Source', '')),
    placementMode: getValue(item, 'placementMode', getValue(item, 'PlacementMode', placementMode || 'current')),
    drawingMode: getValue(item, 'drawingMode', getValue(item, 'DrawingMode', ''))
  }));
}

function validateSelectedPlacementPlanForSave(mode, requestedQuantity) {
  const normalizedMode = mode || 'current';
  if (normalizedMode !== 'split-pages' && normalizedMode !== 'fit-current-page-adjusted') {
    return { valid: true, message: '' };
  }

  const items = state.selectedPageLayoutPreviewPlan || [];
  const quantity = Math.max(1, Math.floor(asNumber(requestedQuantity, 1)));
  if (!Array.isArray(items) || items.length !== quantity) {
    return { valid: false, message: 'Selected placement plan is invalid: item count does not match requested quantity.' };
  }

  const pages = new Set();
  for (const item of items) {
    const pageNumber = asNumber(getValue(item, 'pageNumber', getValue(item, 'PageNumber', 0)), 0) || asNumber(getValue(item, 'pageId', getValue(item, 'PageId', 0)), 0);
    pages.add(pageNumber);
    const valid = asNumber(getValue(item, 'index', getValue(item, 'quantityIndex', getValue(item, 'QuantityIndex', 0))), 0) > 0
      && pageNumber >= 1
      && Number.isFinite(asNumber(getValue(item, 'x', getValue(item, 'X', NaN)), NaN))
      && Number.isFinite(asNumber(getValue(item, 'y', getValue(item, 'Y', NaN)), NaN))
      && asNumber(getValue(item, 'width', getValue(item, 'Width', 0)), 0) > 0
      && asNumber(getValue(item, 'height', getValue(item, 'Height', 0)), 0) > 0
      && Boolean(getValue(item, 'placementMode', getValue(item, 'PlacementMode', '')));
    if (!valid) {
      return { valid: false, message: 'Selected placement plan is invalid: every item must include index, pageNumber, x, y, width, height, and placementMode.' };
    }
  }

  if (normalizedMode === 'fit-current-page-adjusted' && pages.size !== 1) {
    return { valid: false, message: 'Selected placement plan is invalid: adjusted fit mode must contain exactly one page.' };
  }

  return { valid: true, message: '' };
}

function buildOverflowPreviewPlan(currentItems, context, currentRemainingCount, mode) {
  const currentFitsCount = Array.isArray(currentItems) ? currentItems.length : 0;
  const requested = context.quantity;
  const normalizedMode = currentRemainingCount > 0 ? (mode || 'current') : 'current';
  const base = {
    mode: normalizedMode,
    items: currentItems || [],
    plannedItemCount: currentFitsCount,
    selectedPageItemCount: currentFitsCount,
    remainingCount: Math.max(0, currentRemainingCount),
    pageCount: 1,
    source: currentFitsCount > 1 ? 'SmartPlacementEngine.Plan current page' : 'AnalyzeMacroGeometry.placementHint',
    minSpacingX: 5,
    minSpacingY: 5,
    adjustedSpacingX: 0,
    adjustedSpacingY: 0,
    adjustedGridRows: 0,
    adjustedGridColumns: 0,
    overlapDetected: false,
    outsideUsableAreaCount: 0,
    couldFitAllOnCurrentPage: false,
    splitPageCount: 1
  };

  if (currentRemainingCount <= 0) {
    return base;
  }

  if (normalizedMode === 'try-fit-current-page' || normalizedMode === 'fit-current-page-adjusted') {
    const fitPlan = buildAdjustedGridItems(context, requested, base.minSpacingX, base.minSpacingY);
    if (fitPlan.items.length >= requested && fitPlan.couldFitAll) {
      return Object.assign({}, base, {
        items: fitPlan.items,
        plannedItemCount: fitPlan.items.length,
        selectedPageItemCount: fitPlan.items.length,
        remainingCount: 0,
        pageCount: 1,
        mode: 'fit-current-page-adjusted',
        source: 'preview fit-current-page adjusted spacing',
        adjustedSpacingX: fitPlan.spacingX,
        adjustedSpacingY: fitPlan.spacingY,
        adjustedGridRows: fitPlan.rows,
        adjustedGridColumns: fitPlan.columns,
        overlapDetected: fitPlan.overlapDetected,
        outsideUsableAreaCount: fitPlan.outsideUsableAreaCount,
        couldFitAllOnCurrentPage: true
      });
    }

    return Object.assign({}, base, {
      items: fitPlan.items.length ? fitPlan.items : currentItems,
      plannedItemCount: fitPlan.items.length || currentFitsCount,
      selectedPageItemCount: fitPlan.items.length || currentFitsCount,
      remainingCount: Math.max(0, requested - (fitPlan.items.length || currentFitsCount)),
      source: 'preview fit-current-page failed',
      adjustedSpacingX: fitPlan.spacingX,
      adjustedSpacingY: fitPlan.spacingY,
      adjustedGridRows: fitPlan.rows,
      adjustedGridColumns: fitPlan.columns,
      overlapDetected: fitPlan.overlapDetected,
      outsideUsableAreaCount: fitPlan.outsideUsableAreaCount,
      couldFitAllOnCurrentPage: false
    });
  }

  if (normalizedMode === 'split-pages') {
    const splitItems = [];
    let pageNumber = context.targetPageId || 1;
    let nextIndex = 1;
    (currentItems || []).forEach(item => {
      splitItems.push(Object.assign({}, item, {
        pageNumber,
        pageId: pageNumber,
        quantityIndex: nextIndex,
        label: `${context.macroDisplayName || context.macroName} #${nextIndex}`,
        source: 'SmartPlacementEngine.Plan current page'
      }));
      nextIndex += 1;
    });

    let remaining = requested - splitItems.length;
    while (remaining > 0) {
      pageNumber += 1;
      const quantityForPage = Math.min(currentFitsCount || remaining, remaining);
      const pageItems = buildHorizontalPageItems(context, quantityForPage, pageNumber, nextIndex);
      splitItems.push(...pageItems);
      nextIndex += pageItems.length;
      remaining -= pageItems.length;
      if (!pageItems.length) break;
    }

    return Object.assign({}, base, {
      mode: 'split-pages',
      items: splitItems,
      plannedItemCount: splitItems.length,
      selectedPageItemCount: currentFitsCount,
      remainingCount: Math.max(0, requested - splitItems.length),
      pageCount: new Set(splitItems.map(item => item.pageNumber)).size || 1,
      source: 'preview split-pages using SmartPlacement horizontal-row adapter',
      splitPageCount: new Set(splitItems.map(item => item.pageNumber)).size || 1
    });
  }

  return base;
}

function buildAdjustedGridItems(context, requested, minSpacingX, minSpacingY) {
  const innerMargin = 5;
  const innerMinX = context.usableMinX + innerMargin;
  const innerMinY = context.usableMinY + innerMargin;
  const innerMaxX = context.usableMaxX - innerMargin;
  const innerMaxY = context.usableMaxY - innerMargin;
  const usableWidth = Math.max(0, innerMaxX - innerMinX);
  const usableHeight = Math.max(0, innerMaxY - innerMinY);
  const macroWidth = Math.max(0, context.macroWidth);
  const macroHeight = Math.max(0, context.macroHeight);
  const maxCols = macroWidth > 0 ? Math.floor((usableWidth + minSpacingX) / (macroWidth + minSpacingX)) : 0;
  const maxRows = macroHeight > 0 ? Math.floor((usableHeight + minSpacingY) / (macroHeight + minSpacingY)) : 0;
  const capacity = Math.max(0, maxCols * maxRows);
  const quantity = Math.min(requested, capacity);
  if (quantity <= 0) {
    return { items: [], spacingX: 0, spacingY: 0, rows: 0, columns: 0, overlapDetected: false, outsideUsableAreaCount: requested, couldFitAll: false };
  }

  let bestCols = Math.min(maxCols, requested);
  let bestRows = Math.ceil(quantity / bestCols);
  for (let cols = 1; cols <= maxCols; cols += 1) {
    const rows = Math.ceil(quantity / cols);
    if (rows <= maxRows) {
      bestCols = cols;
      bestRows = rows;
      if (cols >= rows) break;
    }
  }

  const usedCols = Math.max(1, bestCols);
  const usedRows = Math.max(1, bestRows);
  const spacingX = usedCols <= 1 ? 0 : Math.max(minSpacingX, (usableWidth - usedCols * macroWidth) / (usedCols - 1));
  const spacingY = usedRows <= 1 ? 0 : Math.max(minSpacingY, (usableHeight - usedRows * macroHeight) / (usedRows - 1));
  const contentWidth = usedCols * macroWidth + (usedCols - 1) * spacingX;
  const contentHeight = usedRows * macroHeight + (usedRows - 1) * spacingY;
  const startX = innerMinX + Math.max(0, (usableWidth - contentWidth) / 2);
  const startY = innerMinY + Math.max(0, (usableHeight - contentHeight) / 2);
  const items = [];
  for (let index = 0; index < quantity; index += 1) {
    const col = index % usedCols;
    const row = Math.floor(index / usedCols);
    const minX = startX + col * (macroWidth + spacingX);
    const minY = startY + row * (macroHeight + spacingY);
    items.push(makePreviewItemFromMin(context, index + 1, context.targetPageId || 1, minX, minY, 'preview adjusted-grid'));
  }
  const overlapDetected = detectPreviewOverlap(items);
  const outsideUsableAreaCount = countOutsideUsableArea(items, context);

  return {
    items,
    spacingX,
    spacingY,
    rows: usedRows,
    columns: usedCols,
    overlapDetected,
    outsideUsableAreaCount,
    couldFitAll: capacity >= requested && !overlapDetected && outsideUsableAreaCount === 0
  };
}

function detectPreviewOverlap(items) {
  for (let a = 0; a < items.length; a += 1) {
    for (let b = a + 1; b < items.length; b += 1) {
      const first = items[a];
      const second = items[b];
      const separated = first.bboxMaxX <= second.bboxMinX
        || second.bboxMaxX <= first.bboxMinX
        || first.bboxMaxY <= second.bboxMinY
        || second.bboxMaxY <= first.bboxMinY;
      if (!separated) return true;
    }
  }
  return false;
}

function countOutsideUsableArea(items, context) {
  return (items || []).filter(item => item.bboxMinX < context.usableMinX
    || item.bboxMinY < context.usableMinY
    || item.bboxMaxX > context.usableMaxX
    || item.bboxMaxY > context.usableMaxY).length;
}

function buildHorizontalPageItems(context, quantity, pageNumber, startIndex) {
  const usableWidth = Math.max(0, context.usableMaxX - context.usableMinX);
  const usableHeight = Math.max(0, context.usableMaxY - context.usableMinY);
  const macroWidth = Math.max(0, context.macroWidth);
  const macroHeight = Math.max(0, context.macroHeight);
  const gapX = 10;
  if (macroWidth <= 0 || macroHeight <= 0 || macroHeight > usableHeight) return [];
  const maxFit = Math.max(0, Math.floor((usableWidth + gapX) / (macroWidth + gapX)));
  const count = Math.min(quantity, maxFit);
  const gapY = Math.max(0, (usableHeight - macroHeight) / 2);
  const contentWidth = count * macroWidth + Math.max(0, count - 1) * gapX;
  const startX = context.usableMinX + Math.max(0, (usableWidth - contentWidth) / 2);
  const startY = context.usableMinY + gapY;
  const items = [];
  for (let index = 0; index < count; index += 1) {
    const minX = startX + index * (macroWidth + gapX);
    items.push(makePreviewItemFromMin(context, startIndex + index, pageNumber, minX, startY, 'preview split-pages horizontal-row adapter'));
  }
  return items;
}

function makePreviewItemFromMin(context, quantityIndex, pageNumber, minX, minY, source) {
  const insertX = minX - context.offsetMinX;
  const insertY = minY - context.offsetMinY;
  return {
    macroId: context.macroId,
    macroName: context.macroName,
    displayName: context.macroDisplayName,
    quantityIndex,
    pageNumber,
    pageId: pageNumber,
    x: insertX,
    y: insertY,
    width: context.macroWidth,
    height: context.macroHeight,
    bboxMinX: minX,
    bboxMinY: minY,
    bboxMaxX: minX + context.macroWidth,
    bboxMaxY: minY + context.macroHeight,
    label: `${context.macroDisplayName || context.macroName} #${quantityIndex}`,
    source
  };
}

function renderPageLayoutPreview(result) {
  console.debug('[EXA Preview Debug] renderPageLayoutPreview input', {
    result,
    hasSvg: !!result?.svg,
    hasCanvas: !!document.getElementById('pageLayoutPreviewCanvas'),
    panelExists: !!document.getElementById('pageLayoutPreviewPanel')
  });
  const panel = document.getElementById('pageLayoutPreviewPanel');
  const canvas = document.getElementById('pageLayoutPreviewCanvas');
  const badges = document.getElementById('pageLayoutPreviewBadges');
  const tabs = document.getElementById('pageLayoutPreviewTabs');
  const overflowPanel = document.getElementById('pageLayoutOverflowPanel');
  if (!canvas || !badges) return;
  const setPreviewState = hasContent => {
    if (!panel) return;
    panel.classList.toggle('preview-empty', !hasContent);
    panel.classList.toggle('preview-has-content', hasContent);
  };
  if (!result) {
    setPreviewState(false);
    canvas.classList.remove('has-preview');
    canvas.innerHTML = '<span>Preview not available</span>';
    badges.innerHTML = '';
    if (tabs) tabs.innerHTML = '';
    if (overflowPanel) {
      overflowPanel.hidden = true;
      overflowPanel.innerHTML = '';
    }
    return;
  }

  const pages = getValue(result, 'pages', getValue(result, 'Pages', [])) || [];
  const activePageNumber = asNumber(getValue(result, 'activePageNumber', 0), 0) || asNumber(getValue(pages[0], 'pageNumber', getValue(pages[0], 'PageNumber', 0)), 0);
  const activePage = Array.isArray(pages)
    ? (pages.find(page => asNumber(getValue(page, 'pageNumber', getValue(page, 'PageNumber', 0)), 0) === activePageNumber) || pages[0])
    : null;
  const svgDataUrl = activePage
    ? getValue(activePage, 'svgDataUrl', getValue(activePage, 'SvgDataUrl', ''))
    : getValue(result, 'svgDataUrl', getValue(result, 'SvgDataUrl', ''));
  const svgPath = activePage
    ? getValue(activePage, 'svgPath', getValue(activePage, 'SvgPath', ''))
    : getValue(result, 'svgPath', getValue(result, 'SvgPath', ''));
  const success = getValue(result, 'success', getValue(result, 'Success', false)) === true;
  if (success && (svgDataUrl || svgPath)) {
    setPreviewState(true);
    canvas.classList.add('has-preview');
    canvas.innerHTML = `<img src="${escapeHtml(svgDataUrl || toLocalAssetUrl(svgPath))}" alt="Page layout preview" />`;
  } else {
    setPreviewState(false);
    canvas.classList.remove('has-preview');
    canvas.innerHTML = `<span>${escapeHtml(getValue(result, 'message', getValue(result, 'Message', 'Preview not available')) || 'Preview not available')}</span>`;
  }

  const warnings = getValue(result, 'warnings', getValue(result, 'Warnings', [])) || [];
  const items = getValue(result, 'items', getValue(result, 'Items', [])) || [];
  const requested = asNumber(getValue(result, 'requestedQuantity', getValue(result, 'RequestedQuantity', 0)), 0);
  const planned = asNumber(getValue(result, 'plannedItemCount', getValue(result, 'PlannedItemCount', Array.isArray(items) ? items.length : 0)), Array.isArray(items) ? items.length : 0);
  const activePageItems = activePage ? (getValue(activePage, 'items', getValue(activePage, 'Items', [])) || []) : [];
  const selectedCount = activePage ? activePageItems.length : asNumber(getValue(result, 'selectedPageItemCount', getValue(result, 'SelectedPageItemCount', planned)), planned);
  const remaining = asNumber(getValue(result, 'remainingCount', getValue(result, 'RemainingCount', Math.max(0, requested - planned))), Math.max(0, requested - planned));
  const pageCount = asNumber(getValue(result, 'pageCount', getValue(result, 'PageCount', Array.isArray(pages) ? pages.length : 1)), Array.isArray(pages) ? pages.length : 1);
  const titleBlockName = getValue(result, 'titleBlockName', getValue(result, 'TitleBlockName', ''));
  const overflowMode = getValue(result, 'overflowHandlingMode', getValue(result, 'OverflowHandlingMode', state.overflowHandlingMode || 'current'));
  const adjustedRows = asNumber(getValue(result, 'adjustedGridRows', getValue(result, 'AdjustedGridRows', 0)), 0);
  const adjustedColumns = asNumber(getValue(result, 'adjustedGridColumns', getValue(result, 'AdjustedGridColumns', 0)), 0);
  const adjustedSpacingX = asNumber(getValue(result, 'adjustedSpacingX', getValue(result, 'AdjustedSpacingX', 0)), 0);
  const adjustedSpacingY = asNumber(getValue(result, 'adjustedSpacingY', getValue(result, 'AdjustedSpacingY', 0)), 0);
  renderPageLayoutOverflowPanel(result, { requested, planned, selectedCount, remaining });
  const badgeList = [];
  if (requested > 0) badgeList.push({ text: `Requested: ${requested}`, kind: '' });
  badgeList.push({ text: `Planned: ${planned}`, kind: '' });
  badgeList.push({ text: `Planned on selected page: ${selectedCount}`, kind: '' });
  badgeList.push({ text: `Remaining: ${remaining}`, kind: remaining > 0 ? 'warn' : '' });
  badgeList.push({ text: `Pages: ${pageCount || 1}`, kind: '' });
  if (overflowMode === 'try-fit-current-page' || overflowMode === 'fit-current-page-adjusted') {
    badgeList.push({ text: 'Adjusted spacing preview', kind: 'warn' });
    badgeList.push({ text: `Layout: adjusted grid`, kind: '' });
    if (adjustedColumns || adjustedRows) badgeList.push({ text: `Columns: ${adjustedColumns} Rows: ${adjustedRows}`, kind: '' });
    badgeList.push({ text: `Spacing: ${formatNumber(adjustedSpacingX)} / ${formatNumber(adjustedSpacingY)}`, kind: '' });
  }
  if (overflowMode === 'split-pages') badgeList.push({ text: 'Split pages preview', kind: '' });
  const macroPreviewMode = getValue(result, 'macroPreviewMode', getValue(result, 'MacroPreviewMode', 'bounding-box'));
  badgeList.push({ text: macroPreviewMode === 'real-svg' ? 'Macro drawing' : 'Bounding box fallback', kind: macroPreviewMode === 'real-svg' ? '' : 'warn' });
  if (getValue(result, 'titleBlockFound', getValue(result, 'TitleBlockFound', false)) === true) {
    badgeList.push({ text: `Title block: ${titleBlockName || 'configured'}`, kind: '' });
  }
  if (getValue(result, 'usedFallbackPage', getValue(result, 'UsedFallbackPage', false)) === true && !titleBlockName) badgeList.push({ text: 'Fallback page used. Configure Default schematic title block in Configurations.', kind: 'warn' });
  if (titleBlockName && getValue(result, 'titleBlockFound', getValue(result, 'TitleBlockFound', false)) !== true) badgeList.push({ text: `Title block not found: ${titleBlockName}`, kind: 'warn' });
  if (remaining > 0 && pageCount <= 1) badgeList.push({ text: 'Remaining copies require additional page(s).', kind: 'warn' });
  if (Array.isArray(items) && items.some(item => getValue(item, 'fitsUsableArea', getValue(item, 'FitsUsableArea', true)) !== true)) badgeList.push({ text: 'Out of usable area', kind: 'error' });
  if (Array.isArray(warnings)) {
    warnings
      .filter(warning => {
        const text = String(warning || '');
        if (/Fallback page used/i.test(text)) return false;
        if (!titleBlockName && /Title block not found|No default schematic title block/i.test(text)) return false;
        if (titleBlockName && /^Title block not found/i.test(text)) return false;
        return true;
      })
      .slice(0, 4)
      .forEach(warning => badgeList.push({ text: warning, kind: /not found|fallback|limited|Could not/i.test(warning) ? 'warn' : '' }));
  }
  badges.innerHTML = badgeList.map(badge => `<span class="layout-badge ${escapeHtml(badge.kind)}">${escapeHtml(badge.text)}</span>`).join('');
  renderBusWireAlignmentActions(state.busWireAlignment, isBusAlignmentSuggestionReliable(state.busWireAlignment));
  if (tabs) {
    tabs.innerHTML = Array.isArray(pages) && pages.length > 1
      ? pages.map(page => {
        const pageNumber = asNumber(getValue(page, 'pageNumber', getValue(page, 'PageNumber', 1)), 1);
        const count = (getValue(page, 'items', getValue(page, 'Items', [])) || []).length;
        return `<button type="button" class="page-layout-tab ${pageNumber === activePageNumber ? 'active' : ''}" data-page-number="${pageNumber}">Page ${pageNumber} (${count})</button>`;
      }).join('')
      : '';
    tabs.querySelectorAll('.page-layout-tab').forEach(button => {
      button.addEventListener('click', () => {
        state.pageLayoutPreview = Object.assign({}, state.pageLayoutPreview || result, {
          activePageNumber: asNumber(button.dataset.pageNumber, activePageNumber)
        });
        renderPageLayoutPreview(state.pageLayoutPreview);
      });
    });
  }
}

function renderPageLayoutOverflowPanel(result, summary) {
  const panel = document.getElementById('pageLayoutOverflowPanel');
  if (!panel) return;
  const requested = summary.requested || 0;
  const selectedCount = summary.selectedCount || 0;
  const remaining = summary.remaining || 0;
  const mode = getValue(result, 'overflowHandlingMode', getValue(result, 'OverflowHandlingMode', state.overflowHandlingMode || 'current'));
  const couldFitAll = getValue(result, 'couldFitAllOnCurrentPage', getValue(result, 'CouldFitAllOnCurrentPage', false)) === true;
  const showDecision = requested > 1 && (remaining > 0 || mode !== 'current');
  if (!showDecision) {
    panel.hidden = true;
    panel.innerHTML = '';
    return;
  }

  let message = `Only ${selectedCount} of ${requested} copies fit on the selected page with the current spacing.`;
  if ((mode === 'try-fit-current-page' || mode === 'fit-current-page-adjusted') && couldFitAll) {
    message = 'All copies fit using adjusted spacing. Preview only.';
  } else if (mode === 'try-fit-current-page' || mode === 'fit-current-page-adjusted') {
    message = 'Cannot fit all copies on the selected page without overlap. Split into additional pages is required.';
  } else if (mode === 'split-pages') {
    const planCheck = validateSelectedPlacementPlanForSave(mode, requested);
    message = planCheck.valid ? 'Split pages will be applied when you click Add Macro.' : 'Split pages preview is invalid and cannot be applied yet.';
  }

  panel.hidden = false;
  panel.innerHTML = `
    <div>${escapeHtml(message)}</div>
    <div class="page-layout-overflow-actions">
      <button type="button" class="ghost tiny page-layout-mode-btn ${mode === 'current' ? 'active' : ''}" data-overflow-mode="current">Current</button>
      <button type="button" class="ghost tiny page-layout-mode-btn ${mode === 'try-fit-current-page' || mode === 'fit-current-page-adjusted' ? 'active' : ''}" data-overflow-mode="fit-current-page-adjusted">Try fit all on this page</button>
      <button type="button" class="ghost tiny page-layout-mode-btn ${mode === 'split-pages' ? 'active' : ''}" data-overflow-mode="split-pages">Split into additional page(s)</button>
    </div>`;
  panel.querySelectorAll('[data-overflow-mode]').forEach(button => {
    button.addEventListener('click', () => {
      state.overflowHandlingMode = button.dataset.overflowMode || 'current';
      generatePageLayoutPreviewFromCurrentAnalysis(false).catch(err => showToast(err.message));
    });
  });
}


function buildProjectRstSqlBusAuditPayload(analysis = state.currentMacroAnalysis || {}) {
  const selectedPage = getSelectedProjectPage();
  const pageMark = asNumber(getValue(selectedPage, 'mark', getValue(selectedPage, 'Mark', document.getElementById('modalExistingPage')?.value || document.getElementById('modalPage')?.value || 0)), 0);
  const pageTag = String(getValue(selectedPage, 'tag', getValue(selectedPage, 'Tag', pageMark ? String(pageMark).padStart(2, '0') : '')) || '').trim();
  const pageName = String(getValue(selectedPage, 'description', getValue(selectedPage, 'Description', '')) || '').trim();
  const pageFileType = asNumber(getValue(selectedPage, 'fileType', getValue(selectedPage, 'FileType', 0)), 0);

  // Prefer explicit page file ids from the project-page list. Avoid using the old bus-alignment
  // project-folder-scan path as the primary source here because it can point to another project folder.
  const explicitPageFileId = asNumber(
    getValue(selectedPage, 'fileId', getValue(selectedPage, 'FileId', getValue(selectedPage, 'pageFileId', getValue(selectedPage, 'PageFileId', 0)))),
    0
  );
  const selectedPagePath = getValue(selectedPage, 'pageDwgPath', getValue(selectedPage, 'PageDwgPath', getValue(selectedPage, 'dwgPath', getValue(selectedPage, 'DwgPath', ''))));
  const inferredPageFileId = inferPageFileIdFromPath(selectedPagePath);

  return {
    projectId: asNumber(getValue(state.sweProject, 'id', getValue(state.sweProject, 'Id', 0)), 0),
    pageFileId: explicitPageFileId || inferredPageFileId,
    pageMark,
    pageFileType,
    pageDwgPath: selectedPagePath || '',
    pageName,
    pageTag,
    targetPhases: ['R', 'S', 'T']
  };
}

function inferPageFileIdFromPath(path) {
  const fileName = String(path || '').split(/[\\/]/).pop() || '';
  const base = fileName.replace(/\.[^.]+$/, '');
  const parsed = Number.parseInt(base, 10);
  return Number.isFinite(parsed) && parsed > 0 ? parsed : 0;
}

async function auditProjectRstSqlBus() {
  const analysis = state.currentMacroAnalysis || {};
  renderProjectRstSqlBusAudit({ message: 'Running SQL R/S/T bus audit...', warnings: [] });
  const payload = buildProjectRstSqlBusAuditPayload(analysis);
  const result = await send('auditProjectRstSqlBus', payload);
  state.projectRstSqlBusAudit = result;
  renderProjectRstSqlBusAudit(result);
  return result;
}

async function diagnoseSqlBusPlacement() {
  const payload = buildSqlBusPlacementPayload();
  state.sqlPlacementDiagnostic = { message: 'Running SQL bus placement diagnostic...', warnings: [] };
  renderSqlPlacementDiagnostic(state.sqlPlacementDiagnostic);
  const result = await send('diagnoseSqlBusPlacement', payload);
  state.sqlPlacementDiagnostic = result;
  renderSqlPlacementDiagnostic(result);
  if (getValue(result, 'success', getValue(result, 'Success', false)) === true) {
    generatePageLayoutPreviewFromCurrentAnalysis(false).catch(err => showToast(err.message));
  }
  return result;
}

async function calibrateSqlBusMacroAnchors() {
  const circuit = findSqlImportedCircuitForCalibration();
  if (!circuit) {
    throw new Error('Import the macro first, then run calibration.');
  }

  const payload = buildSqlBusMacroAnchorCalibrationPayload(circuit);
  renderSqlBusMacroAnchorCalibration({ message: 'Running imported SQL anchor calibration...', warnings: [] });
  const result = await send('calibrateSqlBusMacroAnchors', payload);
  state.sqlAnchorCalibration = result;
  renderSqlBusMacroAnchorCalibration(result);
  return result;
}

function findSqlImportedCircuitForCalibration() {
  const selected = Array.from(state.selectedIds || [])
    .map(id => (state.circuits || []).find(c => String(getValue(c, 'Id', getValue(c, 'id', ''))) === String(id)))
    .find(c => c && isImportedSqlCircuit(c));
  if (selected) return selected;

  const macroId = asNumber(document.getElementById('modalMacroId')?.value, 0);
  const pageMark = asNumber(document.getElementById('modalExistingPage')?.value || document.getElementById('modalPage')?.value, 0);
  const matches = (state.circuits || []).filter(c => {
    const sameMacro = macroId <= 0 || asNumber(getValue(c, 'MacroId', getValue(c, 'macroId', 0)), 0) === macroId;
    const samePage = pageMark <= 0 || asNumber(getValue(c, 'PageMark', getValue(c, 'pageMark', 0)), 0) === pageMark;
    return sameMacro && samePage && isImportedSqlCircuit(c);
  });
  return matches.length ? matches[matches.length - 1] : null;
}

function isImportedSqlCircuit(circuit) {
  const strategy = getValue(circuit, 'PlacementStrategy', getValue(circuit, 'placementStrategy', ''));
  const source = getValue(circuit, 'PlacementSource', getValue(circuit, 'placementSource', ''));
  const status = getImportStatus(circuit);
  return strategy === 'sql-bus-alignment' && source === 'sql-server' && status === 'Imported';
}

function buildSqlBusMacroAnchorCalibrationPayload(circuit) {
  const selectedPage = getSelectedProjectPage();
  const pageDwgPath = getValue(selectedPage, 'pageDwgPath', getValue(selectedPage, 'PageDwgPath', getValue(selectedPage, 'DwgPath', getValue(selectedPage, 'dwgPath', getValue(selectedPage, 'FilePath', getValue(selectedPage, 'filePath', ''))))));
  const explicitPageFileId = asNumber(getValue(selectedPage, 'fileId', getValue(selectedPage, 'FileId', getValue(selectedPage, 'pageFileId', getValue(selectedPage, 'PageFileId', 0)))), 0);
  const circuitPageFileId = asNumber(getValue(circuit, 'PageFileId', getValue(circuit, 'pageFileId', 0)), 0);
  return {
    circuitId: String(getValue(circuit, 'Id', getValue(circuit, 'id', ''))),
    macroId: asNumber(getValue(circuit, 'MacroId', getValue(circuit, 'macroId', document.getElementById('modalMacroId')?.value)), 0),
    macroName: getValue(circuit, 'MacroName', getValue(circuit, 'macroName', document.getElementById('modalMacroName')?.value || '')),
    projectId: asNumber(getValue(state.sweProject, 'id', getValue(state.sweProject, 'Id', 0)), 0),
    pageFileId: circuitPageFileId || explicitPageFileId || inferPageFileIdFromPath(pageDwgPath),
    pageMark: asNumber(getValue(circuit, 'PageMark', getValue(circuit, 'pageMark', 0)), 0),
    pageFileType: asNumber(getValue(circuit, 'PageFileType', getValue(circuit, 'pageFileType', document.getElementById('modalFileType')?.value)), 0),
    pageDwgPath,
    pageName: getValue(circuit, 'PageDescription', getValue(circuit, 'pageDescription', '')),
    pageTag: getValue(circuit, 'PageTag', getValue(circuit, 'pageTag', '')),
    positionX: asNumber(getValue(circuit, 'PositionX', getValue(circuit, 'positionX', 0)), 0),
    positionY: asNumber(getValue(circuit, 'PositionY', getValue(circuit, 'positionY', 0)), 0),
    macroWidth: asNumber(getValue(circuit, 'MacroWidth', getValue(circuit, 'macroWidth', 0)), 0),
    macroHeight: asNumber(getValue(circuit, 'MacroHeight', getValue(circuit, 'macroHeight', 0)), 0)
  };
}

function buildSqlBusPlacementPayload() {
  const analysis = state.currentMacroAnalysis || {};
  const pagePayload = buildPageLayoutPreviewPayload(analysis);
  const selectedPage = getSelectedProjectPage();
  const pageDwgPath = getValue(selectedPage, 'pageDwgPath', getValue(selectedPage, 'PageDwgPath', getValue(selectedPage, 'DwgPath', getValue(selectedPage, 'dwgPath', getValue(selectedPage, 'FilePath', getValue(selectedPage, 'filePath', ''))))));
  const explicitPageFileId = asNumber(getValue(selectedPage, 'fileId', getValue(selectedPage, 'FileId', getValue(selectedPage, 'pageFileId', getValue(selectedPage, 'PageFileId', 0)))), 0);
  return {
    macroId: asNumber(document.getElementById('modalMacroId')?.value, pagePayload.macroId),
    macroName: document.getElementById('modalMacroName')?.value || pagePayload.macroName,
    circuitIdentification: 'diagnostic',
    projectId: asNumber(getValue(state.sweProject, 'id', getValue(state.sweProject, 'Id', 0)), 0),
    pageMode: getPageMode(),
    pageMark: asNumber(document.getElementById('modalExistingPage')?.value || document.getElementById('modalPage')?.value || pagePayload.targetPageId, 0),
    pageTag: getValue(selectedPage, 'tag', getValue(selectedPage, 'Tag', '')),
    pageFileId: explicitPageFileId || inferPageFileIdFromPath(pageDwgPath),
    pageFileType: asNumber(document.getElementById('modalFileType')?.value, 0),
    pageDescription: document.getElementById('modalPageDescription')?.value || pagePayload.targetPageDescription || '',
    pageDwgPath,
    positionMode: 'sql-bus-alignment',
    quantity: Math.max(1, Math.floor(asNumber(document.getElementById('modalQuantity')?.value, 1))),
    sqlPlacementOffsetX: asNumber(document.getElementById('sqlPlacementOffsetX')?.value, 0),
    sqlPlacementOffsetY: asNumber(document.getElementById('sqlPlacementOffsetY')?.value, 0),
    sqlQuantityOverflowMode: getSqlOverflowTargetPagePayload().mode,
    sqlQuantityOverflowTargetPageMark: getSqlOverflowTargetPagePayload().targetPageMark,
    sqlQuantityOverflowTargetPageTag: getSqlOverflowTargetPagePayload().targetPageTag,
    sqlQuantityOverflowTargetPageDescription: getSqlOverflowTargetPagePayload().targetPageDescription
  };
}

function renderSqlBusMacroAnchorCalibration(result) {
  const panel = document.getElementById('sqlAnchorCalibrationPanel');
  const details = document.getElementById('sqlAnchorCalibrationDetails');
  if (!panel || !details) return;
  if (!result) {
    panel.hidden = true;
    details.textContent = '';
    return;
  }

  panel.hidden = false;
  details.textContent = formatSqlBusMacroAnchorCalibration(result);
}

function formatSqlBusMacroAnchorCalibration(result) {
  const measured = getValue(result, 'measuredAnchors', getValue(result, 'MeasuredAnchors', {}));
  const current = getValue(result, 'currentConfiguredAnchor', getValue(result, 'CurrentConfiguredAnchor', {}));
  const differences = getValue(result, 'differences', getValue(result, 'Differences', {}));
  const candidates = getValue(result, 'candidates', getValue(result, 'Candidates', [])) || [];
  const warnings = getValue(result, 'warnings', getValue(result, 'Warnings', [])) || [];
  return [
    '[CALIBRATION]',
    getValue(result, 'message', getValue(result, 'Message', 'Measured anchors from imported SQL geometry')),
    `Project/Page: ${getValue(result, 'projectId', getValue(result, 'ProjectId', ''))} / ${getValue(result, 'pageFileId', getValue(result, 'PageFileId', ''))} (Page ${getValue(result, 'pageMark', getValue(result, 'PageMark', ''))})`,
    `Macro: ${getValue(result, 'macroId', getValue(result, 'MacroId', ''))} ${getValue(result, 'macroName', getValue(result, 'MacroName', ''))}`,
    `Export position: X=${formatNumber(asNumber(getValue(result, 'positionX', getValue(result, 'PositionX', 0)), 0))} Y=${formatNumber(asNumber(getValue(result, 'positionY', getValue(result, 'PositionY', 0)), 0))}`,
    `Search window: X=${formatNumber(asNumber(getValue(result, 'windowMinX', getValue(result, 'WindowMinX', 0)), 0))}-${formatNumber(asNumber(getValue(result, 'windowMaxX', getValue(result, 'WindowMaxX', 0)), 0))} Y=${formatNumber(asNumber(getValue(result, 'windowMinY', getValue(result, 'WindowMinY', 0)), 0))}-${formatNumber(asNumber(getValue(result, 'windowMaxY', getValue(result, 'WindowMaxY', 0)), 0))}`,
    `Detection source: ${getValue(result, 'detectionSource', getValue(result, 'DetectionSource', ''))}`,
    '',
    'Measured anchors from imported SQL geometry',
    formatMeasuredCalibrationAnchor('R', getValue(measured, 'r', getValue(measured, 'R', {}))),
    formatMeasuredCalibrationAnchor('S', getValue(measured, 's', getValue(measured, 'S', {}))),
    formatMeasuredCalibrationAnchor('T', getValue(measured, 't', getValue(measured, 'T', {}))),
    '',
    'Current configured anchors',
    `R=${formatNumber(asNumber(getValue(current, 'macroRRelativeX', getValue(current, 'MacroRRelativeX', 0)), 0))},${formatNumber(asNumber(getValue(current, 'macroRRelativeY', getValue(current, 'MacroRRelativeY', 0)), 0))}`,
    `S=${formatNumber(asNumber(getValue(current, 'macroSRelativeX', getValue(current, 'MacroSRelativeX', 0)), 0))},${formatNumber(asNumber(getValue(current, 'macroSRelativeY', getValue(current, 'MacroSRelativeY', 0)), 0))}`,
    `T=${formatNumber(asNumber(getValue(current, 'macroTRelativeX', getValue(current, 'MacroTRelativeX', 0)), 0))},${formatNumber(asNumber(getValue(current, 'macroTRelativeY', getValue(current, 'MacroTRelativeY', 0)), 0))}`,
    '',
    'Differences',
    formatCalibrationDifference('R', getValue(differences, 'r', getValue(differences, 'R', {}))),
    formatCalibrationDifference('S', getValue(differences, 's', getValue(differences, 'S', {}))),
    formatCalibrationDifference('T', getValue(differences, 't', getValue(differences, 'T', {}))),
    '',
    'Selected SQL candidate segments',
    candidates.length ? candidates.map(formatCalibrationCandidate).join('\n') : 'No candidates.',
    '',
    'Recommendation',
    getValue(result, 'recommendation', getValue(result, 'Recommendation', '')),
    warnings.length ? `Warnings: ${warnings.join(' | ')}` : '',
    getValue(result, 'failureReason', getValue(result, 'FailureReason', '')) ? `Failure: ${getValue(result, 'failureReason', getValue(result, 'FailureReason', ''))}` : ''
  ].filter(line => line !== '').join('\n');
}

function formatMeasuredCalibrationAnchor(phase, anchor) {
  const found = getValue(anchor, 'found', getValue(anchor, 'Found', false)) === true;
  if (!found) return `${phase}: not found`;
  return `${phase}: line=${getValue(anchor, 'lineId', getValue(anchor, 'LineId', ''))} start=${formatNumber(asNumber(getValue(anchor, 'startX', getValue(anchor, 'StartX', 0)), 0))},${formatNumber(asNumber(getValue(anchor, 'startY', getValue(anchor, 'StartY', 0)), 0))} end=${formatNumber(asNumber(getValue(anchor, 'endX', getValue(anchor, 'EndX', 0)), 0))},${formatNumber(asNumber(getValue(anchor, 'endY', getValue(anchor, 'EndY', 0)), 0))} endpoint=${formatNumber(asNumber(getValue(anchor, 'chosenEndpointX', getValue(anchor, 'ChosenEndpointX', 0)), 0))},${formatNumber(asNumber(getValue(anchor, 'chosenEndpointY', getValue(anchor, 'ChosenEndpointY', 0)), 0))} relative=${formatNumber(asNumber(getValue(anchor, 'relativeX', getValue(anchor, 'RelativeX', 0)), 0))},${formatNumber(asNumber(getValue(anchor, 'relativeY', getValue(anchor, 'RelativeY', 0)), 0))}`;
}

function formatCalibrationDifference(phase, diff) {
  return `${phase}: dx=${formatNumber(asNumber(getValue(diff, 'differenceX', getValue(diff, 'DifferenceX', 0)), 0))} dy=${formatNumber(asNumber(getValue(diff, 'differenceY', getValue(diff, 'DifferenceY', 0)), 0))} relevant=${getValue(diff, 'relevant', getValue(diff, 'Relevant', false))}`;
}

function formatCalibrationCandidate(candidate) {
  return `${getValue(candidate, 'phase', getValue(candidate, 'Phase', '?'))}: line=${getValue(candidate, 'lineId', getValue(candidate, 'LineId', ''))} endpoint=${formatNumber(asNumber(getValue(candidate, 'chosenEndpointX', getValue(candidate, 'ChosenEndpointX', 0)), 0))},${formatNumber(asNumber(getValue(candidate, 'chosenEndpointY', getValue(candidate, 'ChosenEndpointY', 0)), 0))} relative=${formatNumber(asNumber(getValue(candidate, 'relativeX', getValue(candidate, 'RelativeX', 0)), 0))},${formatNumber(asNumber(getValue(candidate, 'relativeY', getValue(candidate, 'RelativeY', 0)), 0))} score=${formatNumber(asNumber(getValue(candidate, 'score', getValue(candidate, 'Score', 0)), 0))}`;
}

function renderSqlPlacementDiagnostic(result) {
  const panel = document.getElementById('sqlPlacementDiagnosticPanel');
  const details = document.getElementById('sqlPlacementDiagnosticDetails');
  if (!panel || !details) return;
  if (!result || getPlacementMode() !== 'sql-bus-alignment') {
    panel.hidden = true;
    details.textContent = '';
    renderMotorStarterPlanSummary();
    return;
  }

  panel.hidden = false;
  details.textContent = formatSqlPlacementDiagnostic(result);
  renderMotorStarterPlanSummary();
}

function renderMotorStarterPlanSummary() {
  const panel = document.getElementById('motorStarterPlanPanel');
  const summary = document.getElementById('motorStarterPlanSummary');
  if (!panel || !summary) return;

  const sqlMode = getPlacementMode() === 'sql-bus-alignment';
  panel.hidden = !sqlMode;
  if (!sqlMode) {
    summary.textContent = '';
    return;
  }

  const diagnostic = state.sqlPlacementDiagnostic;
  if (!diagnostic || getValue(diagnostic, 'message', getValue(diagnostic, 'Message', '')).indexOf('Running SQL') === 0) {
    summary.textContent = 'Select a macro and refresh the plan.';
    panel.className = 'motor-starter-plan';
    return;
  }

  const success = getValue(diagnostic, 'success', getValue(diagnostic, 'Success', false)) === true;
  const warnings = getValue(diagnostic, 'warnings', getValue(diagnostic, 'Warnings', [])) || [];
  const allInside = getValue(diagnostic, 'quantityPlanAllInsideRBusRange', getValue(diagnostic, 'QuantityPlanAllInsideRBusRange', true)) === true;
  const quantityPlan = getValue(diagnostic, 'quantityPlan', getValue(diagnostic, 'QuantityPlan', [])) || [];
  const pageMark = getValue(diagnostic, 'pageMark', getValue(diagnostic, 'PageMark', ''));
  const currentCount = Array.isArray(quantityPlan) && quantityPlan.length
    ? quantityPlan.filter(item => {
      const itemPage = getValue(item, 'pageMark', getValue(item, 'PageMark', pageMark));
      const pageIndex = asNumber(getValue(item, 'pageIndex', getValue(item, 'PageIndex', 1)), 1);
      const existingPage = getValue(item, 'existingPage', getValue(item, 'ExistingPage', true));
      return String(itemPage || pageMark) === String(pageMark) && pageIndex <= 1 && existingPage !== false;
    }).length
    : 0;
  const totalCount = Array.isArray(quantityPlan) && quantityPlan.length
    ? quantityPlan.length
    : Math.max(1, Math.floor(asNumber(document.getElementById('modalQuantity')?.value, 1)));
  const displayCurrentCount = Array.isArray(quantityPlan) && quantityPlan.length ? currentCount : totalCount;
  const overflowCount = Array.isArray(quantityPlan) && quantityPlan.length ? Math.max(0, totalCount - currentCount) : 0;
  const spacing = asNumber(getValue(diagnostic, 'quantitySpacingX', getValue(diagnostic, 'QuantitySpacingX', getValue(diagnostic, 'quantityMinSpacingX', getValue(diagnostic, 'QuantityMinSpacingX', 0)))), 0);
  const status = !success || !allInside ? 'Blocked' : (warnings.length ? 'Warning' : 'OK');
  panel.className = `motor-starter-plan ${status.toLowerCase()}`;
  summary.innerHTML = [
    ['Status', `<em class="${statusPillClass(status)}">${escapeHtml(status)}</em>`],
    ['Selected page', escapeHtml(getSelectedProjectPageLabel(pageMark))],
    ['Quantity', escapeHtml(totalCount)],
    ['Fits on selected page', escapeHtml(displayCurrentCount)],
    ['Remaining', escapeHtml(overflowCount)],
    ['Spacing', escapeHtml(spacing ? formatNumber(spacing) : '-')]
  ].map(([label, value]) => `<span><b>${escapeHtml(label)}:</b> ${value}</span>`).join('');
}

function getSelectedProjectPageLabel(fallbackPageMark = '') {
  const select = document.getElementById('modalExistingPage');
  if (select && select.selectedIndex >= 0 && getPageMode() === 'existing') {
    const option = select.options[select.selectedIndex];
    if (option && option.value) {
      return option.textContent || `Page ${option.value}`;
    }
  }

  const pageMark = fallbackPageMark || document.getElementById('modalPage')?.value || '';
  return pageMark ? `Page ${pageMark}` : 'Selected page';
}

function isMotorStarterBusbarPlacementEnabled() {
  return getPlacementMode() === 'sql-bus-alignment';
}

async function prepareMotorStarterBusbarSubmit() {
  const plan = analyzeMotorStarterSqlPlan(await ensureSqlPlacementPlanIsFresh());
  if (plan.fitsCurrentPage) {
    return true;
  }

  const decision = await showMotorStarterOverflowDecisionModal(plan);
  if (decision === 'cancel') {
    return false;
  }

  if (decision === 'split-to-next-page') {
    document.getElementById('sqlQuantityOverflowMode').value = 'split-to-next-page';
    state.sqlQuantityOverflowMode = 'split-to-next-page';
    const refreshed = analyzeMotorStarterSqlPlan(await ensureSqlPlacementPlanIsFresh());
    if (!refreshed.canSubmitPlannedPages) {
      showToast(refreshed.blockingMessage || 'The next page does not have a valid R/S/T bus plan for this quantity.');
      return false;
    }
    return true;
  }

  if (decision === 'fit-current-page-only') {
    if (plan.fits <= 0) {
      showToast('No motor starter macro fits on the selected page.');
      return false;
    }
    document.getElementById('modalQuantity').value = plan.fits;
    document.getElementById('sqlQuantityOverflowMode').value = 'current-page-only';
    state.sqlQuantityOverflowMode = 'current-page-only';
    updateInsertionModeFields();
    const refreshed = analyzeMotorStarterSqlPlan(await ensureSqlPlacementPlanIsFresh());
    if (!refreshed.fitsCurrentPage) {
      showToast(refreshed.blockingMessage || 'Could not confirm a fitting current-page motor starter plan.');
      return false;
    }
    return true;
  }

  return false;
}

async function ensureSqlPlacementPlanIsFresh() {
  return await diagnoseSqlBusPlacement();
}

function analyzeMotorStarterSqlPlan(diagnostic) {
  const requested = Math.max(1, Math.floor(asNumber(document.getElementById('modalQuantity')?.value, 1)));
  const pageMark = asNumber(document.getElementById('modalExistingPage')?.value || document.getElementById('modalPage')?.value, 0);
  const success = getValue(diagnostic, 'success', getValue(diagnostic, 'Success', false)) === true;
  const allInside = getValue(diagnostic, 'quantityPlanAllInsideRBusRange', getValue(diagnostic, 'QuantityPlanAllInsideRBusRange', true)) === true;
  const quantityPlan = getValue(diagnostic, 'quantityPlan', getValue(diagnostic, 'QuantityPlan', [])) || [];
  const warnings = getValue(diagnostic, 'warnings', getValue(diagnostic, 'Warnings', [])) || [];
  const message = getValue(diagnostic, 'message', getValue(diagnostic, 'Message', ''));
  const items = Array.isArray(quantityPlan) ? quantityPlan : [];
  const currentPageItems = items.filter(item => isQuantityPlanItemOnSelectedPage(item, pageMark));
  const fits = items.length ? currentPageItems.length : (success && allInside ? requested : 0);
  const planned = items.length || (success ? requested : 0);
  const remaining = Math.max(0, requested - fits);
  const canSubmitPlannedPages = success && allInside && planned >= requested;
  const blockingMessage = !success
    ? (message || warnings[0] || 'SQL motor starter placement failed.')
    : (!allInside || planned < requested)
      ? (warnings[0] || 'SQL motor starter quantity plan does not fit the available R bus space.')
      : '';

  return {
    diagnostic,
    requested,
    fits,
    remaining,
    planned,
    warnings,
    fitsCurrentPage: success && allInside && fits >= requested,
    canSubmitPlannedPages,
    blockingMessage
  };
}

function isQuantityPlanItemOnSelectedPage(item, selectedPageMark) {
  const pageIndex = asNumber(getValue(item, 'pageIndex', getValue(item, 'PageIndex', 1)), 1);
  const itemPage = asNumber(getValue(item, 'pageMark', getValue(item, 'PageMark', selectedPageMark)), selectedPageMark);
  const continuation = getValue(item, 'continuationPage', getValue(item, 'ContinuationPage', false)) === true;
  const insideRBusRange = getValue(item, 'insideRBusRange', getValue(item, 'InsideRBusRange', true)) === true;
  return insideRBusRange && pageIndex <= 1 && !continuation && (selectedPageMark <= 0 || itemPage === selectedPageMark);
}

function showMotorStarterOverflowDecisionModal(plan) {
  const modal = document.getElementById('motorStarterOverflowModal');
  const message = document.getElementById('motorStarterOverflowMessage');
  const status = document.getElementById('motorStarterOverflowStatus');
  const splitBtn = document.getElementById('motorStarterSplitNextBtn');
  const continuationBtn = document.getElementById('motorStarterCreateContinuationBtn');
  const fitOnlyBtn = document.getElementById('motorStarterFitOnlyBtn');
  const cancelBtn = document.getElementById('motorStarterOverflowCancelBtn');
  if (!modal || !message || !status || !splitBtn || !continuationBtn || !fitOnlyBtn || !cancelBtn) {
    return Promise.resolve('cancel');
  }

  message.textContent = [
    'The selected page does not have enough available R bus space.',
    '',
    `Requested: ${plan.requested}`,
    `Fits on selected page: ${plan.fits}`,
    `Remaining: ${plan.remaining}`,
    `Selected page: ${getSelectedProjectPageLabel()}`
  ].join('\n');
  status.textContent = 'Create continuation page requires backend support and is not available yet.';
  fitOnlyBtn.textContent = plan.fits > 0
    ? `Import only ${plan.fits} and ignore ${plan.remaining}`
    : 'Import only fitting macros';
  fitOnlyBtn.disabled = plan.fits <= 0;
  continuationBtn.disabled = true;
  continuationBtn.title = 'Create continuation page requires backend support and is not available yet.';
  modal.hidden = false;
  modal.style.display = 'grid';

  return new Promise(resolve => {
    const cleanup = decision => {
      modal.hidden = true;
      modal.style.display = 'none';
      splitBtn.onclick = null;
      continuationBtn.onclick = null;
      fitOnlyBtn.onclick = null;
      cancelBtn.onclick = null;
      resolve(decision);
    };

    splitBtn.onclick = () => cleanup('split-to-next-page');
    continuationBtn.onclick = null;
    fitOnlyBtn.onclick = () => cleanup('fit-current-page-only');
    cancelBtn.onclick = () => cleanup('cancel');
  });
}

function formatOverflowModeLabel(mode) {
  switch (mode) {
    case 'current-page-only':
    case 'current':
      return 'current page only';
    case 'split-to-next-page':
    case 'split-pages':
      return 'split to next page';
    case 'split-to-selected-page':
      return 'split to selected page';
    default:
      return mode || 'current page only';
  }
}

function formatSqlPlacementDiagnostic(result) {
  const r = getValue(result, 'r', getValue(result, 'R', {}));
  const s = getValue(result, 's', getValue(result, 'S', {}));
  const t = getValue(result, 't', getValue(result, 'T', {}));
  const warnings = getValue(result, 'warnings', getValue(result, 'Warnings', [])) || [];
  const quantityPlan = getValue(result, 'quantityPlan', getValue(result, 'QuantityPlan', [])) || [];
  const quantityPlanLines = quantityPlan.length ? [
    'Quantity plan:',
    ...quantityPlan.map(item => {
      const index = getValue(item, 'index', getValue(item, 'Index', '?'));
      const x = getValue(item, 'roundedPositionX', getValue(item, 'RoundedPositionX', getValue(item, 'positionX', getValue(item, 'PositionX', ''))));
      const y = getValue(item, 'roundedPositionY', getValue(item, 'RoundedPositionY', getValue(item, 'positionY', getValue(item, 'PositionY', ''))));
      const inside = getValue(item, 'insideRBusRange', getValue(item, 'InsideRBusRange', true));
      const page = getValue(item, 'pageMark', getValue(item, 'PageMark', ''));
      const pageIndex = getValue(item, 'pageIndex', getValue(item, 'PageIndex', ''));
      const existing = getValue(item, 'existingPage', getValue(item, 'ExistingPage', true));
      const pageText = page ? ` page=${page}` : (pageIndex ? ` pageIndex=${pageIndex}` : '');
      return `#${index}${pageText} X=${x} Y=${y} inside R range=${inside} existingPage=${existing}`;
    }),
    `Optimization mode = ${getValue(result, 'quantityOptimizationMode', getValue(result, 'QuantityOptimizationMode', ''))}`,
    `Overflow mode = ${getValue(result, 'quantityOverflowMode', getValue(result, 'QuantityOverflowMode', ''))}`,
    `Requested overflow = ${getValue(result, 'requestedQuantityOverflowMode', getValue(result, 'RequestedQuantityOverflowMode', ''))}`,
    `Overflow target page = ${getValue(result, 'quantityOverflowTargetPageMark', getValue(result, 'QuantityOverflowTargetPageMark', ''))}`,
    `Pages used = ${getValue(result, 'quantityPagesUsed', getValue(result, 'QuantityPagesUsed', ''))}`,
    `Available bus range = ${formatNumber(asNumber(getValue(result, 'quantityAvailableStartX', getValue(result, 'QuantityAvailableStartX', 0)), 0))}-${formatNumber(asNumber(getValue(result, 'quantityAvailableEndX', getValue(result, 'QuantityAvailableEndX', 0)), 0))}`,
    `Group range = ${formatNumber(asNumber(getValue(result, 'quantityGroupStartX', getValue(result, 'QuantityGroupStartX', 0)), 0))}-${formatNumber(asNumber(getValue(result, 'quantityGroupEndX', getValue(result, 'QuantityGroupEndX', 0)), 0))}`,
    `Group width = ${formatNumber(asNumber(getValue(result, 'quantityGroupWidth', getValue(result, 'QuantityGroupWidth', 0)), 0))}`,
    `Min spacing X = ${formatNumber(asNumber(getValue(result, 'quantityMinSpacingX', getValue(result, 'QuantityMinSpacingX', 0)), 0))}`,
    `Preferred spacing X = ${formatNumber(asNumber(getValue(result, 'quantityPreferredSpacingX', getValue(result, 'QuantityPreferredSpacingX', 0)), 0))}`,
    `SpacingX = ${formatNumber(asNumber(getValue(result, 'quantitySpacingX', getValue(result, 'QuantitySpacingX', 0)), 0))}`,
    `Spacing source = ${getValue(result, 'quantitySpacingSource', getValue(result, 'QuantitySpacingSource', ''))}`,
    `All points inside R bus range = ${getValue(result, 'quantityPlanAllInsideRBusRange', getValue(result, 'QuantityPlanAllInsideRBusRange', true))}`
  ] : [];
  return [
    `Fonte do posicionamento: ${escapePlain(getValue(result, 'source', getValue(result, 'Source', 'SQL Server')))}`,
    `Banco: ${escapePlain(getValue(result, 'databaseName', getValue(result, 'DatabaseName', '')))}`,
    `Projeto: ${getValue(result, 'projectId', getValue(result, 'ProjectId', ''))}`,
    `Página: ${getValue(result, 'pageMark', getValue(result, 'PageMark', ''))}`,
    `PageFileId: ${getValue(result, 'pageFileId', getValue(result, 'PageFileId', ''))}`,
    `Regra: ${getValue(result, 'ruleName', getValue(result, 'RuleName', ''))}`,
    `Orientação: ${getValue(result, 'busOrientation', getValue(result, 'BusOrientation', ''))}`,
    `R: Y=${formatNumber(asNumber(getValue(r, 'y', getValue(r, 'Y', 0)), 0))}, X=${formatNumber(asNumber(getValue(r, 'xMin', getValue(r, 'XMin', 0)), 0))}-${formatNumber(asNumber(getValue(r, 'xMax', getValue(r, 'XMax', 0)), 0))}`,
    `S: Y=${formatNumber(asNumber(getValue(s, 'y', getValue(s, 'Y', 0)), 0))}, X=${formatNumber(asNumber(getValue(s, 'xMin', getValue(s, 'XMin', 0)), 0))}-${formatNumber(asNumber(getValue(s, 'xMax', getValue(s, 'XMax', 0)), 0))}`,
    `T: Y=${formatNumber(asNumber(getValue(t, 'y', getValue(t, 'Y', 0)), 0))}, X=${formatNumber(asNumber(getValue(t, 'xMin', getValue(t, 'XMin', 0)), 0))}-${formatNumber(asNumber(getValue(t, 'xMax', getValue(t, 'XMax', 0)), 0))}`,
    `Espaçamento: R-S=${formatNumber(asNumber(getValue(result, 'phaseSpacingRS', getValue(result, 'PhaseSpacingRS', 0)), 0))} S-T=${formatNumber(asNumber(getValue(result, 'phaseSpacingST', getValue(result, 'PhaseSpacingST', 0)), 0))}`,
    `Sobreposição X: ${formatNumber(asNumber(getValue(result, 'xOverlapMin', getValue(result, 'XOverlapMin', 0)), 0))}-${formatNumber(asNumber(getValue(result, 'xOverlapMax', getValue(result, 'XOverlapMax', 0)), 0))}`,
    `Macro: ${document.getElementById('modalMacroName')?.value || getValue(result, 'macroName', '')}`,
    `BBox: MinX=${formatNumber(asNumber(getValue(result, 'macroMinX', getValue(result, 'MacroMinX', 0)), 0))} MinY=${formatNumber(asNumber(getValue(result, 'macroMinY', getValue(result, 'MacroMinY', 0)), 0))} MaxX=${formatNumber(asNumber(getValue(result, 'macroMaxX', getValue(result, 'MacroMaxX', 0)), 0))} MaxY=${formatNumber(asNumber(getValue(result, 'macroMaxY', getValue(result, 'MacroMaxY', 0)), 0))}`,
    `Master: R as master connection point; S/T are spacing validation only`,
    `Page anchor: X=${formatNumber(asNumber(getValue(result, 'pageAnchorX', getValue(result, 'PageAnchorX', getValue(result, 'anchorX', getValue(result, 'AnchorX', 0)))), 0))} Y=${formatNumber(asNumber(getValue(result, 'pageAnchorY', getValue(result, 'PageAnchorY', getValue(result, 'anchorY', getValue(result, 'AnchorY', 0)))), 0))}`,
    `Project R: X=${formatNumber(asNumber(getValue(result, 'projectRX', getValue(result, 'ProjectRX', 0)), 0))} Y=${formatNumber(asNumber(getValue(result, 'projectRY', getValue(result, 'ProjectRY', 0)), 0))}`,
    `Insertion point role: ${getValue(result, 'insertionPointRole', getValue(result, 'InsertionPointRole', ''))}`,
    `This macro uses its insertion point as the R connection point.`,
    `Macro R relative: X=${formatNumber(asNumber(getValue(result, 'macroRRelativeX', getValue(result, 'MacroRRelativeX', 0)), 0))} Y=${formatNumber(asNumber(getValue(result, 'macroRRelativeY', getValue(result, 'MacroRRelativeY', 0)), 0))}`,
    `Macro anchor relative: X=${formatNumber(asNumber(getValue(result, 'macroAnchorXRelativeToExportPosition', getValue(result, 'MacroAnchorXRelativeToExportPosition', 0)), 0))} Y=${formatNumber(asNumber(getValue(result, 'macroAnchorYRelativeToExportPosition', getValue(result, 'MacroAnchorYRelativeToExportPosition', 0)), 0))}`,
    `Macro anchor source: ${getValue(result, 'macroAnchorSource', getValue(result, 'MacroAnchorSource', ''))}`,
    `Âncora: ${getValue(result, 'selectedAnchor', getValue(result, 'SelectedAnchor', 'R'))} (${formatNumber(asNumber(getValue(result, 'anchorX', getValue(result, 'AnchorX', 0)), 0))}, ${formatNumber(asNumber(getValue(result, 'anchorY', getValue(result, 'AnchorY', 0)), 0))})`,
    `Default offset: X=${formatNumber(asNumber(getValue(result, 'defaultOffsetX', getValue(result, 'DefaultOffsetX', 0)), 0))} Y=${formatNumber(asNumber(getValue(result, 'defaultOffsetY', getValue(result, 'DefaultOffsetY', 0)), 0))}`,
    `User offset: X=${formatNumber(asNumber(getValue(result, 'userOffsetX', getValue(result, 'UserOffsetX', getValue(result, 'offsetX', getValue(result, 'OffsetX', 0)))), 0))} Y=${formatNumber(asNumber(getValue(result, 'userOffsetY', getValue(result, 'UserOffsetY', getValue(result, 'offsetY', getValue(result, 'OffsetY', 0)))), 0))}`,
    `Final export position: X=${formatNumber(asNumber(getValue(result, 'finalPositionX', getValue(result, 'FinalPositionX', getValue(result, 'positionX', getValue(result, 'PositionX', 0)))), 0))} Y=${formatNumber(asNumber(getValue(result, 'finalPositionY', getValue(result, 'FinalPositionY', getValue(result, 'positionY', getValue(result, 'PositionY', 0)))), 0))}`,
    `Position rounded: X=${getValue(result, 'positionX', getValue(result, 'PositionX', ''))} Y=${getValue(result, 'positionY', getValue(result, 'PositionY', ''))}`,
    ...quantityPlanLines,
    `Delta R/S/T: R=${formatNumber(asNumber(getValue(result, 'deltaR', getValue(result, 'DeltaR', 0)), 0))} S=${formatNumber(asNumber(getValue(result, 'deltaS', getValue(result, 'DeltaS', 0)), 0))} T=${formatNumber(asNumber(getValue(result, 'deltaT', getValue(result, 'DeltaT', 0)), 0))}`,
    `Delta R/S/T are theoretical, based on configured macro anchors. Use calibrateSqlBusMacroAnchors after import to validate against actual SWE imported SQL geometry.`,
    `Fallback: ${getValue(result, 'fallback', getValue(result, 'Fallback', false))}`,
    warnings.length ? `Warnings: ${warnings.join(' | ')}` : ''
  ].filter(Boolean).join('\n');
}

function escapePlain(value) {
  return String(value ?? '').replace(/\s+/g, ' ').trim();
}

function renderProjectRstSqlBusAudit(result) {
  const panel = document.getElementById('projectRstSqlBusAuditPanel');
  const status = document.getElementById('projectRstSqlBusAuditStatus');
  const preview = document.getElementById('projectRstSqlBusAuditPreview');
  const badges = document.getElementById('projectRstSqlBusAuditBadges');
  const details = document.getElementById('projectRstSqlBusAuditDetails');
  if (!panel || !status || !preview || !badges || !details) return;
  panel.hidden = false;

  if (!result) {
    status.textContent = 'SQL R/S/T audit not run.';
    preview.innerHTML = '<span>No SQL R/S/T preview.</span>';
    badges.innerHTML = '';
    details.textContent = '';
    return;
  }

  const success = getValue(result, 'success', getValue(result, 'Success', false)) === true;
  const message = getValue(result, 'message', getValue(result, 'Message', 'SQL R/S/T audit completed.'));
  const warnings = getValue(result, 'warnings', getValue(result, 'Warnings', [])) || [];
  const phases = getValue(result, 'phases', getValue(result, 'Phases', [])) || [];
  const segments = getValue(result, 'segments', getValue(result, 'Segments', [])) || [];
  const svgDataUrl = getValue(result, 'svgDataUrl', getValue(result, 'SvgDataUrl', ''));
  const databaseName = getValue(result, 'databaseName', getValue(result, 'DatabaseName', ''));
  const pageFileId = asNumber(getValue(result, 'pageFileId', getValue(result, 'PageFileId', 0)), 0);
  const source = getValue(result, 'source', getValue(result, 'Source', 'sql-server'));
  const totalRows = asNumber(getValue(result, 'totalRows', getValue(result, 'TotalRows', segments.length)), segments.length);

  status.textContent = message || 'SQL R/S/T audit completed.';
  preview.innerHTML = svgDataUrl ? `<img src="${escapeHtml(svgDataUrl)}" alt="SQL R/S/T bus audit" />` : '<span>No SQL R/S/T preview.</span>';

  const badgeList = [
    { text: `SQL: ${success ? 'ok' : 'failed'}`, kind: success ? '' : 'warn' },
    { text: `DB: ${databaseName || '-'}`, kind: databaseName ? '' : 'warn' },
    { text: `Page file: ${pageFileId || '-'}`, kind: pageFileId ? '' : 'warn' },
    { text: `File source: ${escapeHtml(getValue(result, 'pageFileIdSource', getValue(result, 'PageFileIdSource', '-')) || '-')}` },
    { text: `Segments: ${totalRows}`, kind: totalRows ? '' : 'warn' },
    { text: `Phases: ${phases.length ? phases.map(p => getValue(p, 'phase', getValue(p, 'Phase', '?'))).join(', ') : '-'}`, kind: phases.length ? '' : 'warn' },
    { text: `Source: ${source}`, kind: '' }
  ];
  if (warnings.length) badgeList.push({ text: warnings[0], kind: 'warn' });
  badges.innerHTML = badgeList.map(badge => `<span class="layout-badge ${escapeHtml(badge.kind)}">${escapeHtml(badge.text)}</span>`).join('');

  const phaseLines = phases.map(phase => {
    const name = getValue(phase, 'phase', getValue(phase, 'Phase', ''));
    const equId = getValue(phase, 'equipotentialId', getValue(phase, 'EquipotentialId', ''));
    const color = getValue(phase, 'color', getValue(phase, 'Color', ''));
    const gauge = getValue(phase, 'sectionOrGauge', getValue(phase, 'SectionOrGauge', ''));
    const count = getValue(phase, 'segmentCount', getValue(phase, 'SegmentCount', 0));
    const y = getValue(phase, 'mainHorizontalY', getValue(phase, 'MainHorizontalY', ''));
    const xMin = getValue(phase, 'mainHorizontalXMin', getValue(phase, 'MainHorizontalXMin', ''));
    const xMax = getValue(phase, 'mainHorizontalXMax', getValue(phase, 'MainHorizontalXMax', ''));
    return `${name}: equ_id=${equId}; color=${color}; gauge=${gauge}; segments=${count}; mainHorizontal=Y ${formatNumber(y)} X ${formatNumber(xMin)}-${formatNumber(xMax)}`;
  });

  const sampleLines = segments.slice(0, 30).map(segment => {
    const phase = getValue(segment, 'phase', getValue(segment, 'Phase', ''));
    const lineId = getValue(segment, 'lineId', getValue(segment, 'LineId', ''));
    const handle = getValue(segment, 'handle', getValue(segment, 'Handle', ''));
    const x1 = getValue(segment, 'startX', getValue(segment, 'StartX', ''));
    const y1 = getValue(segment, 'startY', getValue(segment, 'StartY', ''));
    const x2 = getValue(segment, 'endX', getValue(segment, 'EndX', ''));
    const y2 = getValue(segment, 'endY', getValue(segment, 'EndY', ''));
    return `${phase} line=${lineId} handle=${handle} (${formatNumber(x1)},${formatNumber(y1)}) -> (${formatNumber(x2)},${formatNumber(y2)})`;
  });

  details.textContent = [
    `success=${success}`,
    `source=${source}`,
    `databaseName=${databaseName}`,
    `projectId=${getValue(result, 'projectId', getValue(result, 'ProjectId', ''))}`,
    `pageFileId=${pageFileId}`,
    `pageFileIdSource=${getValue(result, 'pageFileIdSource', getValue(result, 'PageFileIdSource', ''))}`,
    `pageMark=${getValue(result, 'pageMark', getValue(result, 'PageMark', ''))}`,
    `pageFileType=${getValue(result, 'pageFileType', getValue(result, 'PageFileType', ''))}`,
    `pageDwgPath=${getValue(result, 'pageDwgPath', getValue(result, 'PageDwgPath', ''))}`,
    `totalRows=${totalRows}`,
    `warnings=${warnings.join(' | ')}`,
    '',
    'Phase summary:',
    ...phaseLines,
    '',
    'Sample segments:',
    ...sampleLines
  ].join('\n');
}

async function diagnoseBusWireAlignment() {
  const analysis = state.currentMacroAnalysis;
  if (!analysis || getValue(analysis, 'success', false) !== true) {
    showToast('Analyze macro geometry before bus alignment diagnostic.');
    return null;
  }

  renderBusWireAlignment({ message: 'Running bus alignment diagnostic...', warnings: [] });
  const payload = buildBusWireAlignmentPayload(analysis);
  const result = await send('diagnoseBusWireAlignment', payload);
  state.busWireAlignment = result;
  renderBusWireAlignment(result);
  return result;
}

async function diagnosePageDrawingPath() {
  const analysis = state.currentMacroAnalysis || {};
  renderBusWireAlignment({ message: 'Resolving page drawing path...', warnings: [] });
  const payload = buildBusWireAlignmentPayload(analysis);
  const result = await send('resolvePageDrawingPath', payload);
  state.busWireAlignment = {
    success: getValue(result, 'success', getValue(result, 'Success', false)) === true,
    message: getValue(result, 'success', getValue(result, 'Success', false)) === true
      ? 'Page drawing path resolved.'
      : getValue(result, 'errorMessage', getValue(result, 'ErrorMessage', 'Page drawing path not resolved.')),
    pageDwgResolved: getValue(result, 'success', getValue(result, 'Success', false)) === true,
    pageDwgPath: getValue(result, 'resolvedPath', getValue(result, 'ResolvedPath', '')),
    pageDrawingPathSource: getValue(result, 'source', getValue(result, 'Source', '')),
    pageDrawingPathCandidates: getValue(result, 'candidates', getValue(result, 'Candidates', [])) || [],
    pageDrawingPathWarnings: getValue(result, 'warnings', getValue(result, 'Warnings', [])) || [],
    warnings: getValue(result, 'warnings', getValue(result, 'Warnings', [])) || []
  };
  renderBusWireAlignment(state.busWireAlignment);
  return result;
}


function isBusAlignmentSuggestionReliable(result = state.busWireAlignment) {
  if (!result) return false;
  return getValue(result, 'placementSuggestionReliable', getValue(result, 'PlacementSuggestionReliable', false)) === true
    && getValue(result, 'hasReliableMacroAnchors', getValue(result, 'HasReliableMacroAnchors', false)) === true
    && Number.isFinite(asNumber(getValue(result, 'suggestedX', getValue(result, 'SuggestedX', NaN)), NaN))
    && Number.isFinite(asNumber(getValue(result, 'suggestedY', getValue(result, 'SuggestedY', NaN)), NaN));
}

function formatInputNumber(value) {
  const n = asNumber(value, 0);
  return Number.isFinite(n) ? String(Math.round(n * 100) / 100) : '0';
}

function buildBusAlignmentPlanItem(result, payload) {
  const suggestedX = asNumber(getValue(result, 'suggestedX', getValue(result, 'SuggestedX', payload.predictedX)), payload.predictedX);
  const suggestedY = asNumber(getValue(result, 'suggestedY', getValue(result, 'SuggestedY', payload.predictedY)), payload.predictedY);
  const offsetMinX = asNumber(getValue(payload, 'offsetMinX', 0), 0);
  const offsetMinY = asNumber(getValue(payload, 'offsetMinY', 0), 0);
  const offsetMaxX = asNumber(getValue(payload, 'offsetMaxX', payload.macroWidth), payload.macroWidth);
  const offsetMaxY = asNumber(getValue(payload, 'offsetMaxY', payload.macroHeight), payload.macroHeight);
  const pageNumber = asNumber(getValue(payload, 'targetPageId', getValue(payload, 'pageId', 1)), 1);
  return {
    macroId: asNumber(getValue(payload, 'macroId', 0), 0),
    macroName: getValue(payload, 'macroName', ''),
    displayName: getValue(payload, 'macroName', ''),
    quantityIndex: 1,
    pageNumber,
    pageId: pageNumber,
    x: suggestedX,
    y: suggestedY,
    width: asNumber(getValue(payload, 'macroWidth', 0), 0),
    height: asNumber(getValue(payload, 'macroHeight', 0), 0),
    bboxMinX: suggestedX + offsetMinX,
    bboxMinY: suggestedY + offsetMinY,
    bboxMaxX: suggestedX + offsetMaxX,
    bboxMaxY: suggestedY + offsetMaxY,
    fitsUsableArea: true,
    label: getValue(payload, 'macroName', 'Bus aligned macro'),
    source: 'BusWireAlignmentDiagnosticService.suggestedPlacement',
    placementMode: 'bus-alignment',
    drawingMode: 'real-svg'
  };
}

async function applyBusAlignmentSuggestion() {
  const result = state.busWireAlignment;
  if (!isBusAlignmentSuggestionReliable(result)) {
    showToast('Bus alignment suggestion is not reliable yet. Detect real macro anchors first.');
    return;
  }

  const quantity = Math.max(1, Math.floor(asNumber(document.getElementById('modalQuantity')?.value, 1)));
  if (quantity !== 1) {
    showToast('Bus alignment apply currently supports one macro at a time. Sequential placement is the next step.');
    return;
  }

  const analysis = state.currentMacroAnalysis;
  if (!analysis || getValue(analysis, 'success', false) !== true) {
    showToast('Analyze macro geometry before applying bus alignment.');
    return;
  }

  const suggestedX = asNumber(getValue(result, 'suggestedX', getValue(result, 'SuggestedX', 0)), 0);
  const suggestedY = asNumber(getValue(result, 'suggestedY', getValue(result, 'SuggestedY', 0)), 0);
  const payload = buildBusWireAlignmentPayload(analysis);
  const planItem = buildBusAlignmentPlanItem(result, payload);

  const manualToggle = document.getElementById('manualPositionToggle');
  const posX = document.getElementById('modalPositionX');
  const posY = document.getElementById('modalPositionY');
  if (manualToggle) manualToggle.checked = true;
  if (posX) {
    posX.setAttribute('step', 'any');
    posX.value = formatInputNumber(suggestedX);
  }
  if (posY) {
    posY.setAttribute('step', 'any');
    posY.value = formatInputNumber(suggestedY);
  }
  updateManualPositionFields();

  state.appliedBusWireAlignment = {
    x: suggestedX,
    y: suggestedY,
    appliedAt: new Date().toISOString(),
    macroAnchorSource: getValue(result, 'macroAnchorSource', getValue(result, 'MacroAnchorSource', '')),
    selectedGroup: getValue(getValue(result, 'selectedBusGroup', getValue(result, 'SelectedBusGroup', {})), 'id', '')
  };
  state.busWireAlignment = Object.assign({}, result, {
    appliedToManualPosition: true,
    AppliedToManualPosition: true,
    appliedBusAlignmentX: suggestedX,
    appliedBusAlignmentY: suggestedY,
    appliedBusAlignmentAt: state.appliedBusWireAlignment.appliedAt
  });
  state.overflowHandlingMode = 'current';
  state.selectedPageLayoutPreviewPlan = normalizeSelectedPlacementPlan([planItem], 'bus-alignment');
  state.selectedPlacementPlanVersion = 'bus-wire-alignment-v1';
  state.selectedPlacementPlanGeneratedAt = state.appliedBusWireAlignment.appliedAt;

  renderBusWireAlignment(state.busWireAlignment);

  try {
    await generatePageLayoutPreviewFromCurrentAnalysis(false);
  } catch (err) {
    console.warn('[EXA] Bus alignment applied, but preview refresh failed.', err);
  }

  renderBusWireAlignment(state.busWireAlignment);
  showToast('Bus alignment suggestion applied to manual position. Review the preview before adding the macro.');
}

function ensureBusWireAlignmentActions() {
  const badges = document.getElementById('busWireAlignmentBadges');
  if (!badges || !badges.parentNode) return null;
  let actions = document.getElementById('busWireAlignmentActions');
  if (!actions) {
    actions = document.createElement('div');
    actions.id = 'busWireAlignmentActions';
    actions.className = 'page-layout-overflow-actions bus-wire-actions';
    badges.parentNode.insertBefore(actions, badges.nextSibling);
  }
  return actions;
}

function renderBusWireAlignmentActions(result, placementSuggestionReliable) {
  const actions = ensureBusWireAlignmentActions();
  if (!actions) return;
  if (!result) {
    actions.hidden = true;
    actions.innerHTML = '';
    return;
  }

  const applied = getValue(result, 'appliedToManualPosition', getValue(result, 'AppliedToManualPosition', false)) === true
    || Boolean(state.appliedBusWireAlignment);
  const reason = placementSuggestionReliable
    ? 'Applies the suggested X/Y to manual position only. It does not run Excel Automation.'
    : 'Reliable macro anchors and an in-page suggested placement are required before applying alignment.';
  actions.hidden = false;
  const appliedText = applied && state.appliedBusWireAlignment
    ? `Applied to manual X/Y: ${formatNumber(state.appliedBusWireAlignment.x)} / ${formatNumber(state.appliedBusWireAlignment.y)}. Review before Add Macro.`
    : reason;
  actions.innerHTML = `
    <button type="button" class="ghost tiny" id="applyBusAlignmentSuggestionBtn" ${placementSuggestionReliable ? '' : 'disabled'}>${applied ? 'Reapply bus alignment suggestion' : 'Apply bus alignment suggestion'}</button>
    <span class="muted tiny-note">${escapeHtml(appliedText)}</span>`;
  const button = actions.querySelector('#applyBusAlignmentSuggestionBtn');
  if (button) {
    button.addEventListener('click', () => applyBusAlignmentSuggestion().catch(err => showToast(err.message)));
  }
}

function buildBusWireAlignmentPayload(analysis) {
  const pagePayload = buildPageLayoutPreviewPayload(analysis);
  const selectedPage = getSelectedProjectPage();
  const pageDwgPath = getValue(selectedPage, 'pageDwgPath', getValue(selectedPage, 'PageDwgPath', getValue(selectedPage, 'DwgPath', getValue(selectedPage, 'dwgPath', getValue(selectedPage, 'FilePath', getValue(selectedPage, 'filePath', ''))))));
  const pageMark = asNumber(getValue(selectedPage, 'mark', getValue(selectedPage, 'Mark', document.getElementById('modalExistingPage')?.value || document.getElementById('modalPage')?.value || pagePayload.targetPageId || 0)), 0);
  const explicitPageFileId = asNumber(getValue(selectedPage, 'fileId', getValue(selectedPage, 'FileId', getValue(selectedPage, 'pageFileId', getValue(selectedPage, 'PageFileId', 0)))), 0);
  const inferredPageFileId = inferPageFileIdFromPath(pageDwgPath);
  return {
    macroId: pagePayload.macroId,
    macroName: pagePayload.macroName,
    projectId: asNumber(getValue(state.sweProject, 'id', getValue(state.sweProject, 'Id', 0)), 0),
    pageId: pagePayload.targetPageId,
    pageMark,
    pageFileId: explicitPageFileId || inferredPageFileId,
    pageName: pagePayload.targetPageDescription || getValue(selectedPage, 'description', getValue(selectedPage, 'Description', '')),
    pageTag: getValue(selectedPage, 'tag', getValue(selectedPage, 'Tag', '')),
    pageFileType: asNumber(getValue(selectedPage, 'fileType', getValue(selectedPage, 'FileType', 0)), 0),
    pageDwgPath,
    applicationDataFolder: pagePayload.applicationDataFolder,
    targetPhases: ['R', 'S', 'T'],
    usableMinX: pagePayload.usableMinX,
    usableMinY: pagePayload.usableMinY,
    usableMaxX: pagePayload.usableMaxX,
    usableMaxY: pagePayload.usableMaxY,
    currentPlacementX: pagePayload.predictedX,
    currentPlacementY: pagePayload.predictedY,
    macroWidth: pagePayload.macroWidth,
    macroHeight: pagePayload.macroHeight,
    insertionBaseX: pagePayload.insertionBaseX,
    insertionBaseY: pagePayload.insertionBaseY,
    offsetMinX: pagePayload.offsetMinX,
    offsetMinY: pagePayload.offsetMinY,
    offsetMaxX: pagePayload.offsetMaxX,
    offsetMaxY: pagePayload.offsetMaxY
  };
}

function getSelectedProjectPage() {
  const pageMark = asNumber(document.getElementById('modalExistingPage')?.value || document.getElementById('modalPage')?.value, 0);
  return (state.projectPages || []).find(page => asNumber(getValue(page, 'mark', getValue(page, 'Mark', 0)), 0) === pageMark) || {};
}

function renderBusWireAlignment(result) {
  const status = document.getElementById('busWireAlignmentStatus');
  const preview = document.getElementById('busWireAlignmentPreview');
  const badges = document.getElementById('busWireAlignmentBadges');
  const details = document.getElementById('busWireAlignmentDetails');
  if (!status || !preview || !badges || !details) return;

  if (!result) {
    status.textContent = 'Diagnostic not run.';
    preview.innerHTML = '';
    badges.innerHTML = '';
    details.textContent = '';
    renderBusWireAlignmentActions(null, false);
    return;
  }

  const message = getValue(result, 'message', getValue(result, 'Message', 'Diagnostic completed.'));
  const warnings = getValue(result, 'warnings', getValue(result, 'Warnings', [])) || [];
  const wires = getValue(result, 'wireCandidates', getValue(result, 'WireCandidates', [])) || [];
  const groups = getValue(result, 'busGroups', getValue(result, 'BusGroups', [])) || [];
  const anchors = getValue(result, 'macroAnchors', getValue(result, 'MacroAnchors', [])) || [];
  const selectedGroup = getValue(result, 'selectedBusGroup', getValue(result, 'SelectedBusGroup', {}));
  const confidence = asNumber(getValue(result, 'confidence', getValue(result, 'Confidence', 0)), 0);
  const suggestedX = asNumber(getValue(result, 'suggestedX', getValue(result, 'SuggestedX', 0)), 0);
  const suggestedY = asNumber(getValue(result, 'suggestedY', getValue(result, 'SuggestedY', 0)), 0);
  const svgDataUrl = getValue(result, 'svgDataUrl', getValue(result, 'SvgDataUrl', ''));
  const totalEntities = asNumber(getValue(result, 'totalEntities', getValue(result, 'TotalEntities', 0)), 0);
  const entityTypeSummary = getValue(result, 'entityTypeSummary', getValue(result, 'EntityTypeSummary', ''));
  const totalLineSegments = asNumber(getValue(result, 'totalLineSegments', getValue(result, 'TotalLineSegments', 0)), 0);
  const horizontalRawSegmentCount = asNumber(getValue(result, 'horizontalRawSegmentCount', getValue(result, 'HorizontalRawSegmentCount', 0)), 0);
  const horizontalYGroupCount = asNumber(getValue(result, 'horizontalYGroupCount', getValue(result, 'HorizontalYGroupCount', 0)), 0);
  const dxfExists = getValue(result, 'dxfExists', getValue(result, 'DxfExists', false)) === true;
  const dxfFileSize = asNumber(getValue(result, 'dxfFileSize', getValue(result, 'DxfFileSize', 0)), 0);
  const pageDrawingSource = getValue(result, 'pageDrawingPathSource', getValue(result, 'PageDrawingPathSource', ''));
  const pagePath = getValue(result, 'pageDwgPath', getValue(result, 'PageDwgPath', ''));
  const pagePathWarnings = getValue(result, 'pageDrawingPathWarnings', getValue(result, 'PageDrawingPathWarnings', [])) || [];
  const pagePathCandidates = getValue(result, 'pageDrawingPathCandidates', getValue(result, 'PageDrawingPathCandidates', [])) || [];
  const hasReliableMacroAnchors = getValue(result, 'hasReliableMacroAnchors', getValue(result, 'HasReliableMacroAnchors', false)) === true;
  const placementSuggestionReliable = getValue(result, 'placementSuggestionReliable', getValue(result, 'PlacementSuggestionReliable', false)) === true;
  const macroAnchorSource = getValue(result, 'macroAnchorSource', getValue(result, 'MacroAnchorSource', ''));
  const macroDxfPath = getValue(result, 'macroDxfPath', getValue(result, 'MacroDxfPath', ''));
  const macroAnchorCandidateCount = asNumber(getValue(result, 'macroAnchorCandidateCount', getValue(result, 'MacroAnchorCandidateCount', 0)), 0);
  const pageDxfCoordinateMode = getValue(result, 'pageDxfCoordinateMode', getValue(result, 'PageDxfCoordinateMode', ''));
  const pageDxfMinY = asNumber(getValue(result, 'pageDxfMinY', getValue(result, 'PageDxfMinY', 0)), 0);
  const pageDxfMaxY = asNumber(getValue(result, 'pageDxfMaxY', getValue(result, 'PageDxfMaxY', 0)), 0);
  const busSource = getValue(result, 'busSource', getValue(result, 'BusSource', ''));
  const sqlBusPageFileId = asNumber(getValue(result, 'sqlBusPageFileId', getValue(result, 'SqlBusPageFileId', 0)), 0);
  const sqlBusSegmentCount = asNumber(getValue(result, 'sqlBusSegmentCount', getValue(result, 'SqlBusSegmentCount', 0)), 0);
  const placementDeltaYSpread = asNumber(getValue(result, 'placementDeltaYSpread', getValue(result, 'PlacementDeltaYSpread', 0)), 0);
  const placementDeltaYTolerance = asNumber(getValue(result, 'placementDeltaYTolerance', getValue(result, 'PlacementDeltaYTolerance', 0)), 0);
  const placementDeltaYConsistent = getValue(result, 'placementDeltaYConsistent', getValue(result, 'PlacementDeltaYConsistent', false)) === true;
  const placementDeltaYSummary = getValue(result, 'placementDeltaYSummary', getValue(result, 'PlacementDeltaYSummary', ''));

  status.textContent = message || 'Diagnostic completed.';
  preview.innerHTML = svgDataUrl ? `<img src="${escapeHtml(svgDataUrl)}" alt="Bus wire alignment diagnostic" />` : '<span>No diagnostic preview.</span>';
  const phases = getValue(selectedGroup, 'phasesDetected', getValue(selectedGroup, 'PhasesDetected', [])) || [];
  const badgeList = [
    { text: `Confidence: ${formatNumber(confidence)}`, kind: confidence >= 0.7 ? '' : 'warn' },
    { text: `Entities: ${totalEntities}`, kind: totalEntities ? '' : 'warn' },
    { text: `Raw horizontal: ${horizontalRawSegmentCount}`, kind: horizontalRawSegmentCount ? '' : 'warn' },
    { text: `Y groups: ${horizontalYGroupCount}`, kind: horizontalYGroupCount ? '' : 'warn' },
    { text: `Wires: ${wires.length}`, kind: wires.length ? '' : 'warn' },
    { text: `Groups: ${groups.length}`, kind: groups.length ? '' : 'warn' },
    { text: `Anchors: ${anchors.length}`, kind: anchors.length && hasReliableMacroAnchors ? '' : 'warn' },
    { text: `Anchor source: ${macroAnchorSource || '-'}`, kind: hasReliableMacroAnchors ? '' : 'warn' },
    { text: `Anchor candidates: ${macroAnchorCandidateCount}`, kind: macroAnchorCandidateCount ? '' : 'warn' },
    { text: `Suggested: ${formatNumber(suggestedX)} / ${formatNumber(suggestedY)}`, kind: placementSuggestionReliable ? '' : 'warn' },
    { text: `Suggestion: ${placementSuggestionReliable ? 'reliable' : 'disabled'}`, kind: placementSuggestionReliable ? '' : 'warn' },
    { text: `Applied: ${state.appliedBusWireAlignment ? `yes (${formatNumber(state.appliedBusWireAlignment.x)} / ${formatNumber(state.appliedBusWireAlignment.y)})` : '-'}`, kind: state.appliedBusWireAlignment ? '' : 'warn' },
    { text: `Phases: ${Array.isArray(phases) && phases.length ? phases.join(', ') : '-'}`, kind: '' },
    { text: `Page drawing: ${pagePath ? 'found' : 'not found'}`, kind: pagePath ? '' : 'warn' },
    { text: `Bus source: ${busSource || '-'}`, kind: /sql-server/i.test(busSource) ? '' : 'warn' },
    { text: `SQL page: ${sqlBusPageFileId || '-'}`, kind: sqlBusPageFileId ? '' : 'warn' },
    { text: `SQL segments: ${sqlBusSegmentCount || 0}`, kind: sqlBusSegmentCount ? '' : 'warn' },
    { text: `DeltaY spread: ${formatNumber(placementDeltaYSpread)}`, kind: placementDeltaYConsistent || !placementDeltaYSpread ? '' : 'warn' },
    { text: `DeltaY: ${placementDeltaYConsistent ? 'consistent' : 'check'}`, kind: placementDeltaYConsistent ? '' : 'warn' },
    { text: `Coord: ${pageDxfCoordinateMode || '-'}`, kind: pageDxfCoordinateMode === 'flipped-y' ? 'warn' : '' }
  ];
  if (pageDrawingSource) badgeList.push({ text: `Source: ${pageDrawingSource}`, kind: '' });
  if (warnings.length) badgeList.push({ text: warnings[0], kind: 'warn' });
  badges.innerHTML = badgeList.map(badge => `<span class="layout-badge ${escapeHtml(badge.kind)}">${escapeHtml(badge.text)}</span>`).join('');
  details.textContent = [
    `pageDwgResolved=${getValue(result, 'pageDwgResolved', getValue(result, 'PageDwgResolved', false))}`,
    `pageDwgPath=${pagePath}`,
    `pageDrawingPathSource=${pageDrawingSource}`,
    `pageDrawingPathWarnings=${pagePathWarnings.join(' | ')}`,
    `pageDrawingPathCandidates=${pagePathCandidates.slice(0, 12).join(' | ')}`,
    `dxfPath=${getValue(result, 'dxfPath', getValue(result, 'DxfPath', ''))}`,
    `dxfExists=${dxfExists}`,
    `dxfFileSize=${dxfFileSize}`,
    `totalEntities=${totalEntities}`,
    `entityTypes=${entityTypeSummary}`,
    `totalLineSegments=${totalLineSegments}`,
    `horizontalRawSegmentCount=${horizontalRawSegmentCount}`,
    `horizontalYGroupCount=${horizontalYGroupCount}`,
    `selectedGroup=${getValue(selectedGroup, 'id', getValue(selectedGroup, 'Id', ''))}`,
    `macroAnchorSource=${macroAnchorSource}`,
    `macroDxfPath=${macroDxfPath}`,
    `macroAnchorCandidateCount=${macroAnchorCandidateCount}`,
    `hasReliableMacroAnchors=${hasReliableMacroAnchors}`,
    `placementSuggestionReliable=${placementSuggestionReliable}`,
    `pageDxfCoordinateMode=${pageDxfCoordinateMode}`,
    `pageDxfMinY=${pageDxfMinY}`,
    `pageDxfMaxY=${pageDxfMaxY}`,
    `busSource=${busSource}`,
    `sqlBusAuditSuccess=${getValue(result, 'sqlBusAuditSuccess', getValue(result, 'SqlBusAuditSuccess', false))}`,
    `sqlBusDatabaseName=${getValue(result, 'sqlBusDatabaseName', getValue(result, 'SqlBusDatabaseName', ''))}`,
    `sqlBusProjectId=${getValue(result, 'sqlBusProjectId', getValue(result, 'SqlBusProjectId', ''))}`,
    `sqlBusPageFileId=${sqlBusPageFileId}`,
    `sqlBusPageFileIdSource=${getValue(result, 'sqlBusPageFileIdSource', getValue(result, 'SqlBusPageFileIdSource', ''))}`,
    `sqlBusSegmentCount=${sqlBusSegmentCount}`,
    `sqlBusPhaseSummary=${getValue(result, 'sqlBusPhaseSummary', getValue(result, 'SqlBusPhaseSummary', ''))}`,
    `macroAnchors=${anchors.map(a => `${getValue(a, 'phase', getValue(a, 'Phase', ''))}:${formatNumber(asNumber(getValue(a, 'x', getValue(a, 'X', 0)), 0))},${formatNumber(asNumber(getValue(a, 'y', getValue(a, 'Y', 0)), 0))}:${getValue(a, 'source', getValue(a, 'Source', ''))}`).join(' | ')}`,
    `placementDeltaYSummary=${placementDeltaYSummary}`,
    `placementDeltaYSpread=${placementDeltaYSpread}`,
    `placementDeltaYTolerance=${placementDeltaYTolerance}`,
    `placementDeltaYConsistent=${placementDeltaYConsistent}`,
    `appliedBusAlignment=${state.appliedBusWireAlignment ? `${state.appliedBusWireAlignment.x},${state.appliedBusWireAlignment.y}` : ''}`,
    `warning=${warnings.join(' | ')}`,
    'Geometric alignment candidate',
    'Electrical connection must be validated in SWE'
  ].join('\n');
  renderBusWireAlignmentActions(result, placementSuggestionReliable);
}

function normalizeVariable(variable = {}) {
  return {
    name: getValue(variable, 'Name', getValue(variable, 'name', '')),
    value: getValue(variable, 'Value', getValue(variable, 'value', '')),
    source: getValue(variable, 'Source', getValue(variable, 'source', '')),
    entityType: getValue(variable, 'EntityType', getValue(variable, 'entityType', '')),
    handle: getValue(variable, 'Handle', getValue(variable, 'handle', '')),
    layer: getValue(variable, 'Layer', getValue(variable, 'layer', '')),
    componentTag: getValue(variable, 'ComponentTag', getValue(variable, 'componentTag', '')),
    componentName: getValue(variable, 'ComponentName', getValue(variable, 'componentName', '')),
    previewPath: getValue(variable, 'PreviewPath', getValue(variable, 'previewPath', '')),
    line: asNumber(getValue(variable, 'Line', getValue(variable, 'line', 0)), 0),
    isSavedOnly: getValue(variable, 'IsSavedOnly', getValue(variable, 'isSavedOnly', false)) === true,
    warning: getValue(variable, 'Warning', getValue(variable, 'warning', ''))
  };
}

function resetMacroVariables(savedVariables = []) {
  state.currentMacroVariables = Array.isArray(savedVariables)
    ? savedVariables.map(normalizeVariable).filter(variable => variable.name)
    : [];
  state.manufacturerPartsAnalysisIncomplete = false;
  state.manufacturerPartsAnalysisMessage = '';
  renderMacroVariables({ variables: state.currentMacroVariables, warnings: [] });
  buildAndRenderComponentSlots().catch(err => setManufacturerPartsStatus(err.message, 'error'));
}

function setMacroVariablesStatus(message, kind = '') {
  const container = document.getElementById('macroVariables');
  if (!container) return;
  container.dataset.status = message || '';
  container.dataset.statusKind = kind || '';
}

function mergeSavedMacroVariableValues(foundVariables, savedVariables) {
  const savedMap = new Map((savedVariables || []).map(variable => [String(getValue(variable, 'name', getValue(variable, 'Name', ''))).toUpperCase(), variable]));
  const merged = (foundVariables || []).map(variable => {
    const name = getValue(variable, 'name', getValue(variable, 'Name', ''));
    const saved = savedMap.get(String(name).toUpperCase());
    return {
      ...normalizeVariable(variable),
      name,
      value: saved ? getValue(saved, 'value', getValue(saved, 'Value', '')) : getValue(variable, 'value', getValue(variable, 'Value', ''))
    };
  });

  savedMap.forEach(saved => {
    const name = getValue(saved, 'name', getValue(saved, 'Name', ''));
    if (name && !merged.some(variable => String(variable.name).toUpperCase() === String(name).toUpperCase())) {
      merged.push({ ...normalizeVariable(saved), isSavedOnly: true, warning: getValue(saved, 'warning', getValue(saved, 'Warning', 'saved only')) || 'saved only' });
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
  const warnings = getValue(result, 'warnings', getValue(result, 'Warnings', [])) || [];
  const success = getValue(result, 'success', getValue(result, 'Success', true)) === true;
  const structured = getValue(result, 'structuredEwgAnalysisAvailable', getValue(result, 'StructuredEwgAnalysisAvailable', true));
  state.manufacturerPartsAnalysisIncomplete = !success || structured === false || warnings.some(warning => /scan failed|analysis failed|not available|not structurally analyzed/i.test(String(warning || '')));
  state.manufacturerPartsAnalysisMessage = state.manufacturerPartsAnalysisIncomplete
    ? 'Manufacturer part variables could not be fully analyzed because macro variable scan failed.'
    : '';
  state.currentMacroVariables = mergeSavedMacroVariableValues(foundVariables, savedVariables);
  renderMacroVariables({
    variables: state.currentMacroVariables,
    warnings,
    structuredEwgAnalysisAvailable: structured
  });
  const slots = getValue(result, 'componentSlots', getValue(result, 'ComponentSlots', null));
  if (Array.isArray(slots)) {
    state.currentComponentSlots = normalizeSlots(slots);
    renderManufacturerParts();
  } else {
    await buildAndRenderComponentSlots();
  }
  return result;
}

async function diagnoseCurrentMacro() {
  const details = document.getElementById('macroDiagnosticDetails');
  const output = document.getElementById('macroDiagnosticOutput');
  if (!details || !output) return;

  const macroId = asNumber(document.getElementById('modalMacroId')?.value, 0);
  const macroName = document.getElementById('modalMacroName')?.value || '';
  if (macroId <= 0) {
    details.hidden = false;
    details.open = true;
    output.textContent = 'Macro ID is required for diagnostic.';
    return;
  }

  details.hidden = false;
  details.open = true;
  output.textContent = 'Running macro diagnostic...';
  try {
    const result = await send('diagnoseMacro', { macroId, macroName });
    output.textContent = JSON.stringify(result, null, 2);
  } catch (err) {
    output.textContent = err.message || 'Macro diagnostic failed.';
  }
}

function renderMacroVariables(result = {}) {
  const container = document.getElementById('macroVariables');
  const visibleContainer = document.getElementById('macroGeneralVariables');
  if (!container) return;
  const variables = getValue(result, 'variables', state.currentMacroVariables || []);
  const warnings = getValue(result, 'warnings', []);
  const structured = getValue(result, 'structuredEwgAnalysisAvailable', true);
  const messages = [];
  if (Array.isArray(warnings) && warnings.length) {
    messages.push(...warnings.map(warning => cleanTextFromMarkup(warning)).filter(Boolean));
  }
  if (structured === false) {
    messages.push('EWG/DWG was not structurally analyzed. Visible drawing variables may have been missed.');
  }
  container.dataset.variableCount = Array.isArray(variables) ? String(variables.length) : '0';
  container.dataset.status = messages.join('\n');
  renderGeneralMacroVariables(variables, messages);
}

function renderGeneralMacroVariables(variables, messages = []) {
  const container = document.getElementById('macroGeneralVariables');
  if (!container) return;
  const editable = (Array.isArray(variables) ? variables : [])
    .map((variable, index) => ({ variable, index }))
    .filter(item => {
      const name = getValue(item.variable, 'name', getValue(item.variable, 'Name', ''));
      return isValidGeneralMacroVariableName(name) && !isManufacturerPartVariable(name);
    });

  const messageMarkup = (messages || [])
    .map(cleanTextFromMarkup)
    .filter(Boolean)
    .map(message => `<p class="muted warn">${escapeHtml(message)}</p>`)
    .join('');
  if (!editable.length) {
    container.innerHTML = `${messageMarkup}<p class="muted">No editable macro variables detected.</p>`;
    return;
  }

  container.innerHTML = messageMarkup + editable.map(item => {
    const variable = item.variable;
    const name = getValue(variable, 'name', getValue(variable, 'Name', ''));
    const value = getValue(variable, 'value', getValue(variable, 'Value', ''));
    const warning = getValue(variable, 'warning', getValue(variable, 'Warning', ''));
    return `
      <label class="variable-row" data-index="${item.index}">
        <span>${escapeHtml(name)}</span>
        <input value="${escapeHtml(value)}" placeholder="Value" data-variable-value="${item.index}" />
        <small>${escapeHtml(warning || 'Macro variable')}</small>
      </label>`;
  }).join('');

  container.querySelectorAll('[data-variable-value]').forEach(input => {
    input.addEventListener('input', () => {
      collectMacroVariables();
    });
  });
}

function collectMacroVariables() {
  const variables = (state.currentMacroVariables || []).map((variable, index) => ({
    name: getValue(variable, 'name', getValue(variable, 'Name', '')),
    value: document.querySelector(`[data-variable-value="${index}"]`)?.value || getValue(variable, 'value', getValue(variable, 'Value', '')),
    source: getValue(variable, 'source', getValue(variable, 'Source', '')),
    entityType: getValue(variable, 'entityType', getValue(variable, 'EntityType', '')),
    handle: getValue(variable, 'handle', getValue(variable, 'Handle', '')),
    layer: getValue(variable, 'layer', getValue(variable, 'Layer', '')),
    componentTag: getValue(variable, 'componentTag', getValue(variable, 'ComponentTag', '')),
    componentName: getValue(variable, 'componentName', getValue(variable, 'ComponentName', '')),
    previewPath: getValue(variable, 'previewPath', getValue(variable, 'PreviewPath', '')),
    line: asNumber(getValue(variable, 'line', getValue(variable, 'Line', 0)), 0),
    isSavedOnly: getValue(variable, 'isSavedOnly', getValue(variable, 'IsSavedOnly', false)) === true,
    warning: getValue(variable, 'warning', getValue(variable, 'Warning', ''))
  })).filter(variable => variable.name);
  state.currentMacroVariables = variables;
  return variables;
}

function isManufacturerPartVariable(name) {
  const normalized = removeDiacritics(String(name || '').replace(/%/g, '')).toUpperCase().replace(/[^A-Z0-9]/g, '');
  return normalized.includes('MANUFACTURER')
    || normalized.includes('FABRICANTE')
    || normalized.includes('MANUFPART')
    || normalized.includes('REFERENCIA')
    || normalized.includes('REFERENCE')
    || normalized.includes('PARTNUMBER')
    || normalized.includes('CATALOG');
}

function isValidGeneralMacroVariableName(name) {
  return /^%[A-Z0-9_]+%$/.test(String(name || '').trim());
}

function removeDiacritics(value) {
  return String(value || '').normalize('NFD').replace(/[\u0300-\u036f]/g, '');
}

async function buildAndRenderComponentSlots() {
  const existingSlots = state.currentComponentSlots || [];
  state.manufacturerPartsAnalysisIncomplete = false;
  state.manufacturerPartsAnalysisMessage = '';
  const result = await send('buildMacroComponentSlots', { macroVariables: collectMacroVariables() });
  state.currentComponentSlots = normalizeSlots(getValue(result, 'slots', getValue(result, 'Slots', []))).map(slot => {
    const existing = existingSlots.find(item => String(item.slotKey) === String(slot.slotKey));
    const existingPart = existing ? getSlotPart(existing) : null;
    const currentPart = getSlotPart(slot);
    const existingDisplayName = existing ? getValue(existing, 'displayName', getValue(existing, 'DisplayName', '')) : '';
    const slotDisplayName = getValue(slot, 'displayName', getValue(slot, 'DisplayName', ''));
    const preserveExistingName = existingDisplayName && (!slotDisplayName || /^Component\s+\d+$/i.test(slotDisplayName));
    return Object.assign({}, slot, {
      displayName: preserveExistingName ? existingDisplayName : slotDisplayName,
      componentTag: getValue(slot, 'componentTag', '') || (existing ? getValue(existing, 'componentTag', '') : ''),
      componentName: getValue(slot, 'componentName', '') || (existing ? getValue(existing, 'componentName', '') : ''),
      previewPath: getValue(slot, 'previewPath', '') || (existing ? getValue(existing, 'previewPath', '') : ''),
      previewAvailable: getValue(slot, 'previewAvailable', false) || (existing ? getValue(existing, 'previewAvailable', false) : false),
      previewFailureReason: getValue(slot, 'previewFailureReason', '') || (existing ? getValue(existing, 'previewFailureReason', '') : ''),
      selectedPart: currentPart || existingPart
    });
  });
  renderManufacturerParts();
}

function normalizeSlots(slots) {
  return (slots || []).map(slot => ({
    slotKey: String(getValue(slot, 'SlotKey', getValue(slot, 'slotKey', 'default'))),
    slotIndex: asNumber(getValue(slot, 'SlotIndex', getValue(slot, 'slotIndex', 1)), 1),
    displayName: getValue(slot, 'DisplayName', getValue(slot, 'displayName', 'Component')),
    componentTag: getValue(slot, 'ComponentTag', getValue(slot, 'componentTag', '')),
    componentName: getValue(slot, 'ComponentName', getValue(slot, 'componentName', '')),
    technicalCode: getValue(slot, 'TechnicalCode', getValue(slot, 'technicalCode', '')),
    manufacturerVariableName: getValue(slot, 'ManufacturerVariableName', getValue(slot, 'manufacturerVariableName', '')),
    manufacturerValue: getValue(slot, 'ManufacturerValue', getValue(slot, 'manufacturerValue', '')),
    referenceVariableName: getValue(slot, 'ReferenceVariableName', getValue(slot, 'referenceVariableName', '')),
    referenceValue: getValue(slot, 'ReferenceValue', getValue(slot, 'referenceValue', '')),
    descriptionVariableName: getValue(slot, 'DescriptionVariableName', getValue(slot, 'descriptionVariableName', '')),
    descriptionValue: getValue(slot, 'DescriptionValue', getValue(slot, 'descriptionValue', '')),
    previewPath: getValue(slot, 'PreviewPath', getValue(slot, 'previewPath', '')),
    previewSvgDataUrl: getValue(slot, 'previewSvgDataUrl', getValue(slot, 'PreviewSvgDataUrl', '')),
    previewWebViewUrl: getValue(slot, 'previewWebViewUrl', getValue(slot, 'PreviewWebViewUrl', '')),
    previewError: getValue(slot, 'previewError', getValue(slot, 'PreviewError', '')),
    previewLabel: getValue(slot, 'PreviewLabel', getValue(slot, 'previewLabel', 'Preview unavailable')),
    previewFailureReason: getValue(slot, 'PreviewFailureReason', getValue(slot, 'previewFailureReason', 'thumbnail generation not implemented')),
    previewAvailable: getValue(slot, 'PreviewAvailable', getValue(slot, 'previewAvailable', false)) === true,
    previewLoading: getValue(slot, 'previewLoading', false) === true,
    hasManufacturerVariable: getValue(slot, 'HasManufacturerVariable', getValue(slot, 'hasManufacturerVariable', false)) === true,
    hasReferenceVariable: getValue(slot, 'HasReferenceVariable', getValue(slot, 'hasReferenceVariable', false)) === true,
    selectedPart: getValue(slot, 'selectedPart', getValue(slot, 'SelectedPart', null))
  }));
}

function setManufacturerPartsStatus(message, kind = '') {
  const container = document.getElementById('manufacturerParts');
  if (!container) return;
  container.innerHTML = `<p class="muted ${escapeHtml(kind)}">${escapeHtml(message)}</p>`;
}

function compactVariableName(name) {
  return String(name || '').replace(/^%|%$/g, '') || 'missing';
}

function renderComponentPreviewContent(previewImage, slot) {
  if (!previewImage) {
    return `<span>${slot.previewLoading ? 'Generating...' : 'No preview'}</span>`;
  }

  const svgMarkup = decodeSvgDataUrl(previewImage);
  if (svgMarkup) {
    const normalizedSvg = sanitizeSvgPreviewMarkup(svgMarkup);
    if (normalizedSvg) {
      return `<div class="component-preview-fit" data-preview-kind="svg">${normalizedSvg}</div>`;
    }
  }

  return `<img src="${escapeHtml(previewImage)}" alt="${escapeHtml(slot.displayName)}" />`;
}

function decodeSvgDataUrl(value) {
  const text = String(value || '');
  const match = text.match(/^data:image\/svg\+xml(?:;charset=[^;,]+)?(;base64)?,(.*)$/i);
  if (!match) return '';
  try {
    const payload = match[2] || '';
    if (!match[1]) return decodeURIComponent(payload);
    const binary = atob(payload);
    if (typeof TextDecoder === 'function') {
      const bytes = Uint8Array.from(binary, char => char.charCodeAt(0));
      return new TextDecoder('utf-8').decode(bytes);
    }
    return binary;
  } catch {
    return '';
  }
}

function sanitizeSvgPreviewMarkup(markup) {
  try {
    const doc = new DOMParser().parseFromString(markup, 'image/svg+xml');
    const svg = doc.documentElement;
    if (!svg || svg.nodeName.toLowerCase() !== 'svg' || svg.querySelector('parsererror')) return '';

    svg.querySelectorAll('script, foreignObject, text, tspan, title, desc').forEach(node => node.remove());
    svg.querySelectorAll('*').forEach(node => {
      [...node.attributes].forEach(attribute => {
        const name = attribute.name.toLowerCase();
        const value = String(attribute.value || '').trim().toLowerCase();
        if (name.startsWith('on') || value.startsWith('javascript:')) {
          node.removeAttribute(attribute.name);
        }
      });
    });

    svg.setAttribute('xmlns', 'http://www.w3.org/2000/svg');
    svg.setAttribute('preserveAspectRatio', 'xMidYMid meet');
    svg.removeAttribute('width');
    svg.removeAttribute('height');
    svg.classList.add('component-preview-svg');
    return new XMLSerializer().serializeToString(svg);
  } catch {
    return '';
  }
}

function fitComponentPreviewContent(root = document) {
  const previews = root.querySelectorAll('.part-preview.available');
  previews.forEach(preview => {
    const svg = preview.querySelector('svg');
    if (svg) {
      fitSvgPreview(svg);
      return;
    }

    const canvas = preview.querySelector('canvas');
    if (canvas) {
      fitCanvasPreview(canvas);
    }
  });
}

function fitSvgPreview(svg) {
  requestAnimationFrame(() => {
    try {
      if (!svg || !svg.isConnected || typeof svg.getBBox !== 'function') return;
      const usefulBox = getUsefulSvgPreviewBox(svg);
      const box = usefulBox || svg.getBBox();
      if (!box || box.width <= 0 || box.height <= 0) return;

      if (!normalizeSvgPreviewGeometry(svg, box)) {
        applyFittedSvgViewBox(svg, box);
      }
    } catch {
      svg.setAttribute('preserveAspectRatio', 'xMidYMid meet');
    }
  });
}

function getUsefulSvgPreviewBox(svg) {
  const geometrySelector = 'path,line,polyline,polygon,rect,circle,ellipse,use';
  const boxes = [...svg.querySelectorAll(geometrySelector)]
    .map(element => getSvgElementPreviewBox(element))
    .filter(Boolean);
  if (!boxes.length) return null;

  const overall = unionPreviewBoxes(boxes);
  if (!overall || overall.width <= 0 || overall.height <= 0) return null;

  const wireLike = boxes.filter(item => isExternalWireLikePreviewElement(item, overall));
  const usefulBoxes = boxes.filter(item => !wireLike.includes(item));
  if (!usefulBoxes.length || usefulBoxes.length < Math.max(2, Math.ceil(boxes.length * 0.08))) {
    return null;
  }

  const cluster = findMainSvgPreviewCluster(usefulBoxes, overall);
  if (!cluster || cluster.width <= 0 || cluster.height <= 0) return null;

  const overallArea = Math.max(overall.width * overall.height, 1);
  const clusterArea = Math.max(cluster.width * cluster.height, 1);
  if (clusterArea < overallArea * 0.002) return null;

  wireLike.forEach(item => {
    item.element.setAttribute('data-preview-filtered', 'external-wire');
    item.element.style.display = 'none';
  });
  return cluster;
}

function getSvgElementPreviewBox(element) {
  try {
    const style = window.getComputedStyle(element);
    if (style.display === 'none' || style.visibility === 'hidden' || style.opacity === '0') return null;
    const box = element.getBBox();
    if (!box || (box.width <= 0 && box.height <= 0)) return null;
    return {
      element,
      x: box.x,
      y: box.y,
      width: Math.max(box.width, 0),
      height: Math.max(box.height, 0)
    };
  } catch {
    return null;
  }
}

function unionPreviewBoxes(items) {
  const boxes = items.map(item => item.box || item);
  if (!boxes.length) return null;
  const minX = Math.min(...boxes.map(box => box.x));
  const minY = Math.min(...boxes.map(box => box.y));
  const maxX = Math.max(...boxes.map(box => box.x + box.width));
  const maxY = Math.max(...boxes.map(box => box.y + box.height));
  return {
    x: minX,
    y: minY,
    width: maxX - minX,
    height: maxY - minY
  };
}

function isExternalWireLikePreviewElement(item, overall) {
  const width = Math.max(item.width, 0);
  const height = Math.max(item.height, 0);
  const longSide = Math.max(width, height);
  const shortSide = Math.max(Math.min(width, height), 0);
  const overallLongSide = Math.max(overall.width, overall.height);
  const edgeToleranceX = Math.max(overall.width * 0.04, 1);
  const edgeToleranceY = Math.max(overall.height * 0.04, 1);
  const touchesOuterEdge =
    item.x <= overall.x + edgeToleranceX
    || item.y <= overall.y + edgeToleranceY
    || item.x + item.width >= overall.x + overall.width - edgeToleranceX
    || item.y + item.height >= overall.y + overall.height - edgeToleranceY;
  const veryLong = longSide >= overallLongSide * 0.42;
  const veryThin = shortSide <= Math.max(overallLongSide * 0.025, 1.5);
  const extremeAspect = longSide / Math.max(shortSide, 1) >= 10;
  return touchesOuterEdge && veryLong && veryThin && extremeAspect;
}

function findMainSvgPreviewCluster(items, overall) {
  const paddedItems = items.map(item => ({
    box: padPreviewBox(item, 1.5),
    source: item
  }));
  const threshold = Math.max(Math.min(overall.width, overall.height) * 0.16, 6);
  const visited = new Set();
  const clusters = [];

  paddedItems.forEach((item, index) => {
    if (visited.has(index)) return;
    const queue = [index];
    const members = [];
    visited.add(index);
    while (queue.length) {
      const currentIndex = queue.shift();
      const current = paddedItems[currentIndex];
      members.push(current.source);
      paddedItems.forEach((candidate, candidateIndex) => {
        if (visited.has(candidateIndex)) return;
        if (previewBoxGap(current.box, candidate.box) <= threshold) {
          visited.add(candidateIndex);
          queue.push(candidateIndex);
        }
      });
    }
    clusters.push(members);
  });

  const overallCenter = {
    x: overall.x + overall.width / 2,
    y: overall.y + overall.height / 2
  };
  const ranked = clusters.map(members => {
    const box = unionPreviewBoxes(members);
    const weight = members.reduce((sum, member) => {
      return sum + Math.max(member.width, 1) * Math.max(member.height, 1) + Math.max(member.width, member.height);
    }, 0);
    const center = {
      x: box.x + box.width / 2,
      y: box.y + box.height / 2
    };
    const distance = Math.hypot(center.x - overallCenter.x, center.y - overallCenter.y);
    const maxDistance = Math.max(Math.hypot(overall.width, overall.height) / 2, 1);
    const centrality = 1 - Math.min(distance / maxDistance, 1);
    return {
      box,
      score: weight * (0.75 + centrality * 0.5) * Math.min(1.35, Math.max(0.75, members.length / Math.max(items.length, 1) * 3))
    };
  }).sort((a, b) => b.score - a.score);

  return ranked[0]?.box || null;
}

function padPreviewBox(box, amount) {
  return {
    x: box.x - amount,
    y: box.y - amount,
    width: box.width + amount * 2,
    height: box.height + amount * 2
  };
}

function previewBoxGap(a, b) {
  const dx = Math.max(0, Math.max(a.x, b.x) - Math.min(a.x + a.width, b.x + b.width));
  const dy = Math.max(0, Math.max(a.y, b.y) - Math.min(a.y + a.height, b.y + b.height));
  return Math.hypot(dx, dy);
}

function applyFittedSvgViewBox(svg, box) {
  const marginX = Math.max(box.width * 0.07, 1);
  const marginY = Math.max(box.height * 0.07, 1);
  const fitted = {
    x: box.x - marginX,
    y: box.y - marginY,
    width: box.width + marginX * 2,
    height: box.height + marginY * 2
  };
  svg.setAttribute('viewBox', `${fitted.x} ${fitted.y} ${fitted.width} ${fitted.height}`);
  svg.setAttribute('preserveAspectRatio', 'xMidYMid meet');
  svg.classList.add('fitted');
}

function normalizeSvgPreviewGeometry(svg, box) {
  try {
    if (!svg || svg.dataset.previewNormalized === 'true' || !box || box.width <= 0 || box.height <= 0) return false;
    const marginX = Math.max(box.width * 0.07, 1);
    const marginY = Math.max(box.height * 0.07, 1);
    const finalWidth = box.width + marginX * 2;
    const finalHeight = box.height + marginY * 2;
    const normalizedGroup = document.createElementNS('http://www.w3.org/2000/svg', 'g');
    normalizedGroup.setAttribute('data-preview-normalized-content', 'true');
    normalizedGroup.setAttribute('transform', `translate(${marginX - box.x} ${marginY - box.y})`);

    const retainedRootElements = new Set(['defs', 'style', 'metadata']);
    [...svg.childNodes].forEach(node => {
      if (node.nodeType === Node.ELEMENT_NODE && retainedRootElements.has(node.nodeName.toLowerCase())) return;
      normalizedGroup.appendChild(node);
    });
    svg.appendChild(normalizedGroup);
    svg.setAttribute('viewBox', `0 0 ${finalWidth} ${finalHeight}`);
    svg.setAttribute('preserveAspectRatio', 'xMidYMid meet');
    svg.dataset.previewNormalized = 'true';
    svg.classList.add('fitted');
    return true;
  } catch {
    return false;
  }
}

function fitCanvasPreview(canvas) {
  try {
    const context = canvas.getContext('2d', { willReadFrequently: true });
    if (!context || canvas.width <= 0 || canvas.height <= 0) return;
    const data = context.getImageData(0, 0, canvas.width, canvas.height);
    let minX = canvas.width;
    let minY = canvas.height;
    let maxX = -1;
    let maxY = -1;
    for (let y = 0; y < canvas.height; y += 1) {
      for (let x = 0; x < canvas.width; x += 1) {
        const index = (y * canvas.width + x) * 4;
        if (data.data[index + 3] > 8) {
          minX = Math.min(minX, x);
          minY = Math.min(minY, y);
          maxX = Math.max(maxX, x);
          maxY = Math.max(maxY, y);
        }
      }
    }
    if (maxX < minX || maxY < minY) return;

    const sourceWidth = maxX - minX + 1;
    const sourceHeight = maxY - minY + 1;
    const copy = document.createElement('canvas');
    copy.width = canvas.width;
    copy.height = canvas.height;
    copy.getContext('2d').drawImage(canvas, 0, 0);
    context.clearRect(0, 0, canvas.width, canvas.height);
    const margin = 6;
    const scale = Math.min((canvas.width - margin * 2) / sourceWidth, (canvas.height - margin * 2) / sourceHeight);
    const targetWidth = sourceWidth * scale;
    const targetHeight = sourceHeight * scale;
    context.drawImage(
      copy,
      minX,
      minY,
      sourceWidth,
      sourceHeight,
      (canvas.width - targetWidth) / 2,
      (canvas.height - targetHeight) / 2,
      targetWidth,
      targetHeight
    );
  } catch {
    // Canvas pixels can be unreadable for external images; keep the original preview.
  }
}

function renderManufacturerParts() {
  const container = document.getElementById('manufacturerParts');
  if (!container) return;
  const slots = getOrderedManufacturerSlots(state.currentComponentSlots || []);
  if (!slots.length) {
    container.innerHTML = state.manufacturerPartsAnalysisIncomplete
      ? `<p class="muted warn">${escapeHtml(state.manufacturerPartsAnalysisMessage || 'Manufacturer part variables could not be fully analyzed because macro variable scan failed.')}</p>`
      : '<p class="muted">No manufacturer part variables detected.</p>';
    return;
  }

  let lastGroupKey = '';
  container.innerHTML = slots.map(slot => {
    const groupKey = manufacturerGroupKey(slot);
    const groupHeader = state.groupManufacturerSymbols && groupKey !== lastGroupKey
      ? `<div class="part-group-header">${escapeHtml(slot.displayName || fallbackComponentName(slot))}</div>`
      : '';
    lastGroupKey = groupKey;
    const selectedPart = getSlotPart(slot);
    const importSources = getImportSourcesForSlot(slot);
    const selectedMarkup = selectedPart ? `
      <div class="selected-part-card compact">
        <span>${escapeHtml(formatSelectedPart(selectedPart))}</span>
        ${selectedPart.description ? `<small>${escapeHtml(selectedPart.description)}</small>` : ''}
      </div>` : '<span class="muted part-empty-state">No manufacturer part selected.</span>';
    const missingPieces = [];
    if (!slot.hasReferenceVariable) missingPieces.push('part variable');
    if (!slot.hasManufacturerVariable) missingPieces.push('manufacturer variable');
    const incompleteBadge = missingPieces.length
      ? '<span class="status-pill slot-incomplete">Incomplete</span>'
      : '';
    const incompleteNotice = missingPieces.length
      ? `<small class="slot-incomplete-note">Incomplete pair: missing ${escapeHtml(missingPieces.join(' and '))}.</small>`
      : '';
    const manufacturerVariable = compactVariableName(slot.manufacturerVariableName);
    const referenceVariable = compactVariableName(slot.referenceVariableName);
    const variableDetailsMarkup = `
      <div class="part-variable-details">
        <span><b>Variables:</b> ${escapeHtml(referenceVariable)} / ${escapeHtml(manufacturerVariable)}</span>
        ${incompleteNotice}
      </div>`;
    const importMarkup = importSources.length ? `
      <label class="part-import">
        <span>Import from...</span>
        <select class="import-part-select" data-slot-key="${escapeHtml(slot.slotKey)}">
          <option value="">Choose source</option>
          ${importSources.map(source => `<option value="${escapeHtml(source.slotKey)}">${escapeHtml(source.displayName)} - ${escapeHtml(formatSelectedPart(getSlotPart(source)))}</option>`).join('')}
        </select>
      </label>` : '';
    const diagnostic = state.previewDiagnostics.get(String(slot.slotKey));
    const diagnosticMarkup = PREVIEW_DEBUG_MODE && diagnostic ? renderPreviewDiagnostic(diagnostic) : '';
    const previewImage = getSlotPreviewImage(slot);
    return `
      ${groupHeader}
      <article class="part-slot">
        <div class="part-preview ${previewImage ? 'available' : ''}" title="${escapeHtml(previewImage ? '' : (slot.previewError || slot.previewFailureReason || ''))}">
          ${renderComponentPreviewContent(previewImage, slot)}
        </div>
        <div class="part-slot-main">
          <div class="part-slot-title">
            <strong>${escapeHtml(slot.displayName || fallbackComponentName(slot))}</strong>
            ${selectedPart ? '<span class="status-pill imported">Part selected</span>' : '<span class="status-pill pending">No part</span>'}
            ${incompleteBadge}
          </div>
          ${slot.technicalCode && slot.technicalCode !== slot.displayName ? `<span class="muted technical-code">${escapeHtml(slot.technicalCode)}</span>` : ''}
          ${selectedMarkup}
          ${variableDetailsMarkup}
        </div>
        <div class="part-actions">
          <button type="button" class="ghost tiny choose-part-btn" data-slot-key="${escapeHtml(slot.slotKey)}">Choose part</button>
          ${slot.technicalCode ? `<button type="button" class="ghost tiny generate-preview-btn" data-slot-key="${escapeHtml(slot.slotKey)}">${slot.previewAvailable ? 'Refresh preview' : 'Preview'}</button>` : ''}
          ${PREVIEW_DEBUG_MODE && slot.technicalCode ? `<button type="button" class="ghost tiny diagnose-preview-btn" data-slot-key="${escapeHtml(slot.slotKey)}">Diagnose preview</button>` : ''}
          ${importMarkup}
        </div>
        ${diagnosticMarkup}
      </article>`;
  }).join('');

  fitComponentPreviewContent(container);

  container.querySelectorAll('.choose-part-btn').forEach(button => {
    button.addEventListener('click', () => openPartPicker(button.dataset.slotKey));
  });
  container.querySelectorAll('.import-part-select').forEach(select => {
    select.addEventListener('change', () => {
      if (!select.value) return;
      importManufacturerPartFromSlot(select.dataset.slotKey, select.value);
      select.value = '';
    });
  });
  container.querySelectorAll('.diagnose-preview-btn').forEach(button => {
    button.addEventListener('click', () => diagnoseSymbolPreview(button.dataset.slotKey).catch(err => showToast(err.message)));
  });
  container.querySelectorAll('.generate-preview-btn').forEach(button => {
    button.addEventListener('click', () => generateSymbolPreview(button.dataset.slotKey).catch(err => showToast(err.message)));
  });
}

function getOrderedManufacturerSlots(slots) {
  return [...(slots || [])].sort((a, b) => {
    const nameCompare = String(a?.displayName || '').localeCompare(String(b?.displayName || ''), undefined, { sensitivity: 'base' });
    if (nameCompare !== 0) return nameCompare;
    const codeCompare = String(a?.technicalCode || '').localeCompare(String(b?.technicalCode || ''), undefined, { sensitivity: 'base' });
    if (codeCompare !== 0) return codeCompare;
    return asNumber(a?.slotIndex, 0) - asNumber(b?.slotIndex, 0);
  });
}

function manufacturerGroupKey(slot) {
  return `${String(slot?.technicalCode || '').toUpperCase()}|${String(slot?.displayName || '').toUpperCase()}`;
}

function renderPreviewDiagnostic(result) {
  const warnings = getValue(result, 'warnings', []) || [];
  const entityTypes = getValue(result, 'entityTypes', getValue(result, 'EntityTypes', [])) || [];
  const box = getValue(result, 'boundingBox', null);
  const boxKnown = box && getValue(box, 'isKnown', getValue(box, 'IsKnown', false)) === true;
  const boxText = boxKnown
    ? `${formatNumber(getValue(box, 'minX', getValue(box, 'MinX', 0)))}, ${formatNumber(getValue(box, 'minY', getValue(box, 'MinY', 0)))} -> ${formatNumber(getValue(box, 'maxX', getValue(box, 'MaxX', 0)))}, ${formatNumber(getValue(box, 'maxY', getValue(box, 'MaxY', 0)))}`
    : 'unknown';
  const entityText = entityTypes.length
    ? entityTypes.slice(0, 6).map(item => `${getValue(item, 'type', getValue(item, 'Type', '?'))}:${getValue(item, 'count', getValue(item, 'Count', 0))}`).join(', ')
    : 'none';
  const selectedDwgPath = getValue(result, 'selectedDwgPath', getValue(result, 'SelectedDwgPath', getValue(result, 'expectedDwgPath', '')));
  const selectedOdaPath = getValue(result, 'selectedOdaPath', getValue(result, 'SelectedOdaPath', getValue(result, 'odaExecutablePath', '')));
  const dxfPath = getValue(result, 'dxfOutputPath', getValue(result, 'DxfOutputPath', getValue(result, 'dxfPath', getValue(result, 'DxfPath', ''))));
  const entityCount = asNumber(getValue(result, 'entityCount', getValue(result, 'EntityCount', -1)), -1);
  const dwgFound = getValue(result, 'dwgExists', getValue(result, 'DwgExists', false)) === true || Boolean(selectedDwgPath);
  const odaFound = getValue(result, 'odaAvailable', getValue(result, 'OdaAvailable', false)) === true || Boolean(selectedOdaPath);
  const dxfFound = getValue(result, 'dxfExists', getValue(result, 'DxfExists', false)) === true || Boolean(dxfPath);
  const conversionOk = getValue(result, 'conversionSuccess', getValue(result, 'ConversionSuccess', false)) === true || dxfFound;
  const readerFound = getValue(result, 'readerSuccess', getValue(result, 'ReaderSuccess', false)) === true || entityCount >= 0;
  const lines = [
    `DWG: ${dwgFound ? 'found' : 'not found'} - ${selectedDwgPath}`,
    `ODA: ${odaFound ? 'found' : 'not found'} - ${selectedOdaPath}`,
    `DXF conversion: ${conversionOk ? 'success' : 'failed'} (${getValue(result, 'conversionElapsedMs', 0)} ms)`,
    `DXF: ${dxfFound ? 'found' : 'not found'} - ${dxfPath}`,
    `Reader: ${readerFound ? 'success' : 'failed'} (${getValue(result, 'readerElapsedMs', 0)} ms)`,
    `Entities: ${entityCount} ${entityText}`,
    `Bounding box: ${boxText}`,
    `Message: ${getValue(result, 'errorMessage', '') || getValue(result, 'conversionMessage', '') || 'Diagnostic finished.'}`
  ];
  if (warnings.length) {
    lines.push(`Warnings: ${warnings.slice(0, 6).join(' | ')}`);
  }

  return `
    <div class="preview-diagnostic-output">
      <strong>Preview diagnostic</strong>
      <pre>${escapeHtml(lines.join('\n'))}</pre>
    </div>`;
}

async function diagnoseSymbolPreview(slotKey) {
  const slot = (state.currentComponentSlots || []).find(item => String(item.slotKey) === String(slotKey));
  if (!slot || !slot.technicalCode) {
    showToast('Missing technicalCode for symbol preview.');
    return;
  }

  state.previewDiagnostics.set(String(slotKey), {
    symbolCode: slot.technicalCode,
    errorMessage: 'Running preview diagnostic...',
    warnings: []
  });
  renderManufacturerParts();

  try {
    const payload = buildSymbolPreviewPayload(slot);
    if (PREVIEW_DEBUG_MODE) console.debug('[EXA] diagnoseSymbolPreview', payload);
    const result = await send('diagnoseSymbolPreview', payload);
    state.previewDiagnostics.set(String(slotKey), result || {});
    renderManufacturerParts();
    showToast(getValue(result, 'success', false) ? 'Preview diagnostic finished.' : (getValue(result, 'errorMessage', '') || 'Preview diagnostic finished with warnings.'));
  } catch (err) {
    state.previewDiagnostics.set(String(slotKey), {
      symbolCode: slot.technicalCode,
      errorMessage: err.message,
      warnings: [err.message]
    });
    renderManufacturerParts();
    throw err;
  }
}

async function generateSymbolPreview(slotKey) {
  const slot = (state.currentComponentSlots || []).find(item => String(item.slotKey) === String(slotKey));
  if (!slot || !slot.technicalCode) {
    showToast('Missing technicalCode for symbol preview.');
    return;
  }

  slot.previewLoading = true;
  slot.previewFailureReason = 'Generating SVG preview...';
  renderManufacturerParts();

  try {
    const payload = buildSymbolPreviewPayload(slot);
    if (PREVIEW_DEBUG_MODE) console.debug('[EXA] generateSymbolPreview', payload);
    const result = await send('generateSymbolPreview', payload);
    if (PREVIEW_DEBUG_MODE) console.debug('[EXA] generateSymbolPreview result', result);
    const success = getValue(result, 'success', getValue(result, 'Success', false)) === true;
    const svgDataUrl = getValue(result, 'svgDataUrl', getValue(result, 'SvgDataUrl', ''));
    const svgPath = getValue(result, 'svgPath', getValue(result, 'SvgPath', ''));
    const webViewUrl = getValue(result, 'webViewUrl', getValue(result, 'WebViewUrl', ''));
    const hasPreviewImage = Boolean(svgDataUrl || webViewUrl || svgPath);
    const renderedEntityCount = asNumber(getValue(result, 'renderedEntityCount', getValue(result, 'RenderedEntityCount', 0)), 0);
    if (success && hasPreviewImage) {
      slot.previewAvailable = true;
      slot.previewSvgDataUrl = svgDataUrl;
      slot.previewPath = svgPath;
      slot.previewWebViewUrl = webViewUrl;
      slot.previewError = '';
      slot.previewLabel = 'Symbol preview';
      slot.previewFailureReason = '';
      state.previewDiagnostics.delete(String(slotKey));
      state.previewResults.set(String(slotKey), {
        ...(result || {}),
        previewError: ''
      });
      showToast('Preview generated.');
    } else {
      slot.previewAvailable = false;
      slot.previewSvgDataUrl = '';
      slot.previewPath = '';
      slot.previewWebViewUrl = '';
      slot.previewError = getValue(result, 'errorMessage', getValue(result, 'ErrorMessage', '')) || (renderedEntityCount <= 0 ? 'SVG not generated because renderedEntityCount=0.' : 'SVG preview generation failed.');
      slot.previewFailureReason = slot.previewError;
      state.previewResults.set(String(slotKey), {
        ...(result || {}),
        previewError: slot.previewError
      });
      showToast(slot.previewFailureReason);
    }
  } catch (err) {
    slot.previewAvailable = false;
    slot.previewSvgDataUrl = '';
    slot.previewPath = '';
    slot.previewWebViewUrl = '';
    slot.previewError = err.message;
    slot.previewFailureReason = err.message;
    state.previewResults.set(String(slotKey), {
      success: false,
      previewError: err.message,
      errorMessage: err.message,
      renderedEntityCount: 0
    });
    throw err;
  } finally {
    slot.previewLoading = false;
    renderManufacturerParts();
  }
}

function getSlotPreviewImage(slot) {
  if (!slot) return '';
  if (slot.previewSvgDataUrl) return slot.previewSvgDataUrl;
  if (slot.previewPath) return toPreviewImageUrl(slot.previewPath);
  if (slot.previewWebViewUrl) return toPreviewImageUrl(slot.previewWebViewUrl);
  return '';
}

function buildSymbolPreviewPayload(slot) {
  const technicalCode = String(slot?.technicalCode || '').trim();
  return {
    symbolCode: technicalCode,
    SymbolCode: technicalCode,
    technicalCode
  };
}

function getSlotPart(slot) {
  if (!slot) return null;
  const selected = slot.selectedPart || null;
  if (selected && (selected.manufacturer || selected.reference)) {
    return selected;
  }
  if (!slot.manufacturerValue && !slot.referenceValue) return null;
  return {
    manufacturer: slot.manufacturerValue || '',
    reference: slot.referenceValue || '',
    description: slot.descriptionValue || '',
    classification: ''
  };
}

function getImportSourcesForSlot(targetSlot) {
  return (state.currentComponentSlots || []).filter(slot => {
    if (!slot || String(slot.slotKey) === String(targetSlot?.slotKey)) return false;
    const part = getSlotPart(slot);
    return Boolean(part && (part.manufacturer || part.reference));
  });
}

function formatSelectedPart(part) {
  if (!part) return '';
  const manufacturer = part.manufacturer || '-';
  const reference = part.reference || '-';
  return `${manufacturer} / ${reference}`;
}

function fallbackComponentName(slot) {
  const index = asNumber(getValue(slot, 'slotIndex', getValue(slot, 'SlotIndex', 0)), 0);
  return index > 0 ? `Component ${index}` : 'Component';
}

function toLocalAssetUrl(path) {
  if (!path) return '';
  if (/^(file|https?):/i.test(path)) return path;
  return `file:///${String(path).replace(/\\/g, '/')}`;
}

function toPreviewImageUrl(path) {
  if (!path) return '';
  if (/^data:image\//i.test(path)) return path;
  return toLocalAssetUrl(path);
}

function openPartPicker(slotKey) {
  state.partPickerSlotKey = String(slotKey || 'default');
  state.partLibrary.page = 1;
  state.partLibrary.totalCount = 0;
  state.partLibrary.lastItems = [];
  document.getElementById('partSearchQuery').value = '';
  document.getElementById('partSearchManufacturer').value = '';
  document.getElementById('partSearchClassification').value = '';
  document.getElementById('partPickerStatus').textContent = 'Enter filters and search.';
  document.getElementById('partResultsBody').innerHTML = '<tr><td colspan="5" class="empty">No search yet.</td></tr>';
  renderPartLibraryPagination();
  renderPartDetails(null);
  renderPartSuggestions(getCurrentPartPickerSlot());
  const modal = document.getElementById('partPickerModal');
  modal.hidden = false;
  modal.style.display = 'grid';
  loadManufacturerPartLibraryFacets().catch(() => {});
}

function closePartPicker() {
  const modal = document.getElementById('partPickerModal');
  modal.hidden = true;
  modal.style.display = 'none';
  state.partPickerSlotKey = null;
}

function getCurrentPartPickerSlot() {
  return (state.currentComponentSlots || []).find(slot => String(slot.slotKey) === String(state.partPickerSlotKey)) || null;
}

function renderPartSuggestions(slot) {
  const text = document.getElementById('partSuggestionText');
  const actions = document.getElementById('partSuggestionActions');
  if (!text || !actions) return;
  if (!slot) {
    text.textContent = 'Select a component to see suggestions.';
    actions.innerHTML = '';
    return;
  }

  const voltage = document.getElementById('projectPowerVoltage')?.value || document.getElementById('projectCommandVoltage')?.value || '';
  const tokens = [
    slot.componentTag,
    slot.componentName,
    slot.displayName,
    voltage ? `${voltage}V` : ''
  ].filter(Boolean);

  text.textContent = tokens.length
    ? `Based on ${tokens.join(' / ')}.`
    : 'No component data available for suggestions.';

  const suggestions = [
    { label: 'Use component name', field: 'classification', value: slot.componentName || slot.displayName || '' },
    { label: 'Use component tag', field: 'query', value: slot.componentTag || '' },
    { label: 'Use project voltage', field: 'query', value: voltage ? `${voltage}V` : '' }
  ].filter(item => item.value);

  actions.innerHTML = suggestions.length
    ? suggestions.map(item => `<button type="button" class="ghost suggestion-btn" data-field="${escapeHtml(item.field)}" data-value="${escapeHtml(item.value)}">${escapeHtml(item.label)}</button>`).join('')
    : '<span class="muted">No suggested filters.</span>';

  actions.querySelectorAll('.suggestion-btn').forEach(button => {
    button.addEventListener('click', () => {
      const targetId = button.dataset.field === 'classification' ? 'partSearchClassification' : 'partSearchQuery';
      document.getElementById(targetId).value = button.dataset.value || '';
      state.partLibrary.page = 1;
      searchManufacturerParts().catch(err => {
        document.getElementById('partPickerStatus').textContent = err.message;
      });
    });
  });
}

async function openSwePartLibrary() {
  const status = document.getElementById('partPickerStatus');
  const slot = getCurrentPartPickerSlot();
  if (!slot) {
    status.textContent = 'No component selected.';
    return;
  }

  const queryInput = document.getElementById('partSearchQuery');
  if (!queryInput.value.trim()) {
    queryInput.value = [slot.referenceValue, slot.displayName, slot.technicalCode].filter(Boolean).join(' ');
  }
  state.partLibrary.page = 1;
  await searchManufacturerParts();
}

async function searchManufacturerParts() {
  const status = document.getElementById('partPickerStatus');
  const slot = getCurrentPartPickerSlot();
  status.textContent = 'Searching manufacturer parts...';
  document.getElementById('partResultsBody').innerHTML = '<tr><td colspan="5" class="empty">Searching catalog.</td></tr>';
  try {
    const result = await send('searchManufacturerPartLibrary', buildManufacturerPartLibrarySearchPayload(slot));
    const success = getValue(result, 'success', getValue(result, 'Success', true)) === true;
    if (!success) {
      status.textContent = getValue(result, 'message', getValue(result, 'Message', 'Search failed.'));
      document.getElementById('partResultsBody').innerHTML = '<tr><td colspan="5" class="empty">Search failed.</td></tr>';
      renderPartLibraryPagination();
      return;
    }

    const items = getValue(result, 'items', getValue(result, 'Items', []));
    state.partLibrary.lastItems = Array.isArray(items) ? items : [];
    state.partLibrary.totalCount = asNumber(getValue(result, 'totalCount', getValue(result, 'TotalCount', state.partLibrary.lastItems.length)), state.partLibrary.lastItems.length);
    state.partLibrary.page = asNumber(getValue(result, 'page', getValue(result, 'Page', state.partLibrary.page)), state.partLibrary.page);
    state.partLibrary.pageSize = asNumber(getValue(result, 'pageSize', getValue(result, 'PageSize', state.partLibrary.pageSize)), state.partLibrary.pageSize);
    renderPartResults(items);
    renderPartLibraryPagination();
    status.textContent = Array.isArray(items) && items.length
      ? `${state.partLibrary.totalCount} result(s). Page ${state.partLibrary.page}.`
      : 'No manufacturer parts found for the current filters.';
  } catch (err) {
    status.textContent = err.message || 'Could not query manufacturer part library.';
    document.getElementById('partResultsBody').innerHTML = '<tr><td colspan="5" class="empty">Search failed.</td></tr>';
    renderPartLibraryPagination();
  }
}

function renderPartResults(items) {
  const body = document.getElementById('partResultsBody');
  if (!Array.isArray(items) || !items.length) {
    body.innerHTML = '<tr><td colspan="5" class="empty">No manufacturer parts found for the current filters.</td></tr>';
    renderPartDetails(null);
    return;
  }

  body.innerHTML = items.map((item, index) => `
    <tr class="part-result-row" data-index="${index}">
      <td>${escapeHtml(getValue(item, 'Manufacturer', getValue(item, 'manufacturer', '')))}</td>
      <td>${escapeHtml(getValue(item, 'Reference', getValue(item, 'reference', '')))}</td>
      <td>${escapeHtml(getValue(item, 'Description', getValue(item, 'description', '')))}</td>
      <td>${escapeHtml(getValue(item, 'Classification', getValue(item, 'classification', getValue(item, 'ClassificationPath', getValue(item, 'classificationPath', '')))))}</td>
      <td><button type="button" class="primary select-part-btn" data-index="${index}">Select</button></td>
    </tr>`).join('');

  body.querySelectorAll('.select-part-btn').forEach(button => {
    button.addEventListener('click', () => applyManufacturerPart(items[asNumber(button.dataset.index, 0)]));
  });
  body.querySelectorAll('.part-result-row').forEach(row => {
    row.addEventListener('click', event => {
      if (event.target && event.target.closest('button')) return;
      renderPartDetails(items[asNumber(row.dataset.index, 0)]);
    });
  });
  renderPartDetails(items[0]);
}

function buildManufacturerPartLibrarySearchPayload(slot) {
  const voltage = document.getElementById('projectPowerVoltage')?.value || document.getElementById('projectCommandVoltage')?.value || '';
  return {
    slotIndex: slot ? asNumber(slot.slotIndex, 0) : 0,
    searchText: document.getElementById('partSearchQuery').value.trim(),
    manufacturer: document.getElementById('partSearchManufacturer').value.trim(),
    classificationPath: document.getElementById('partSearchClassification').value.trim(),
    page: state.partLibrary.page,
    pageSize: state.partLibrary.pageSize,
    technicalCode: slot ? slot.technicalCode || '' : '',
    displayName: slot ? slot.displayName || slot.componentName || '' : '',
    voltage,
    current: ''
  };
}

async function loadManufacturerPartLibraryFacets() {
  if (state.partLibrary.facetsLoaded) return;
  const result = await send('getManufacturerPartLibraryFacets', buildManufacturerPartLibrarySearchPayload(getCurrentPartPickerSlot()));
  const success = getValue(result, 'success', getValue(result, 'Success', false)) === true;
  if (!success) return;
  renderFacetDatalist('manufacturerFacetOptions', getValue(result, 'manufacturers', getValue(result, 'Manufacturers', [])));
  renderFacetDatalist('classificationFacetOptions', getValue(result, 'classifications', getValue(result, 'Classifications', [])));
  state.partLibrary.facetsLoaded = true;
}

function renderFacetDatalist(id, items) {
  const datalist = document.getElementById(id);
  if (!datalist || !Array.isArray(items)) return;
  datalist.innerHTML = items.slice(0, 160).map(item => {
    const value = getValue(item, 'value', getValue(item, 'Value', ''));
    return value ? `<option value="${escapeHtml(value)}"></option>` : '';
  }).join('');
}

function renderPartLibraryPagination() {
  const text = document.getElementById('partPaginationText');
  const prev = document.getElementById('partPrevPageBtn');
  const next = document.getElementById('partNextPageBtn');
  if (!text || !prev || !next) return;

  const totalPages = Math.max(1, Math.ceil(state.partLibrary.totalCount / state.partLibrary.pageSize));
  text.textContent = state.partLibrary.totalCount
    ? `Page ${state.partLibrary.page} of ${totalPages}`
    : 'No pages';
  prev.disabled = state.partLibrary.page <= 1;
  next.disabled = state.partLibrary.page >= totalPages;
}

function renderPartDetails(item) {
  const panel = document.getElementById('partDetailsPanel');
  if (!panel) return;
  if (!item) {
    panel.innerHTML = '<span class="muted">Select a row to inspect catalog details.</span>';
    return;
  }

  panel.innerHTML = `
    <div><strong>${escapeHtml(getValue(item, 'Reference', getValue(item, 'reference', '')) || 'No reference')}</strong></div>
    <div>${escapeHtml(getValue(item, 'Manufacturer', getValue(item, 'manufacturer', '')))}</div>
    <div class="muted">${escapeHtml(getValue(item, 'Description', getValue(item, 'description', '')))}</div>
    <div class="muted">${escapeHtml(getValue(item, 'ClassificationPath', getValue(item, 'classificationPath', getValue(item, 'Classification', getValue(item, 'classification', '')))))}</div>
  `;
}

function scheduleManufacturerPartLibrarySearch() {
  window.clearTimeout(state.partLibrary.debounceTimer);
  state.partLibrary.debounceTimer = window.setTimeout(() => {
    state.partLibrary.page = 1;
    searchManufacturerParts().catch(err => {
      document.getElementById('partPickerStatus').textContent = err.message;
    });
  }, 300);
}

async function testManufacturerCatalogConnection() {
  const status = document.getElementById('partPickerStatus');
  status.textContent = 'Testing manufacturer catalog connection...';
  document.getElementById('partResultsBody').innerHTML = '<tr><td colspan="5" class="empty">Connection test running.</td></tr>';
  try {
    const result = await send('testManufacturerCatalogConnection');
    const success = getValue(result, 'success', getValue(result, 'Success', false)) === true;
    const host = getValue(result, 'host', getValue(result, 'Host', ''));
    const database = getValue(result, 'database', getValue(result, 'Database', 'tew_catalog'));
    const userProvided = getValue(result, 'userProvided', getValue(result, 'UserProvided', false)) === true;
    status.textContent = `${getValue(result, 'message', getValue(result, 'Message', 'Connection test completed.'))} Host: ${host || '-'} | Database: ${database} | User: ${userProvided ? 'provided' : 'missing'}`;
    document.getElementById('partResultsBody').innerHTML = success
      ? '<tr><td colspan="5" class="empty">Connection OK. Run a search to list parts.</td></tr>'
      : '<tr><td colspan="5" class="empty">Connection failed.</td></tr>';
  } catch (err) {
    status.textContent = err.message || 'Connection test failed.';
    document.getElementById('partResultsBody').innerHTML = '<tr><td colspan="5" class="empty">Connection failed.</td></tr>';
  }
}

async function discoverManufacturerPartApi() {
  const status = document.getElementById('manufacturerPartApiDiscoveryStatus');
  const body = document.getElementById('manufacturerPartApiDiscoveryBody');
  const output = document.getElementById('manufacturerPartApiTestOutput');
  if (!status || !body) return;

  status.textContent = 'Discovering EwAPI manufacturer part calls...';
  body.innerHTML = '<tr><td colspan="5" class="empty">Discovery running.</td></tr>';
  if (output) output.textContent = '';

  try {
    const result = await send('discoverManufacturerPartApi');
    const items = getValue(result, 'items', getValue(result, 'Items', [])) || [];
    status.textContent = `${getValue(result, 'message', getValue(result, 'Message', 'Discovery completed.'))} ${items.length} members found.`;
    renderManufacturerPartApiDiscovery(items);
  } catch (err) {
    status.textContent = err.message || 'Discovery failed.';
    body.innerHTML = '<tr><td colspan="5" class="empty">Discovery failed.</td></tr>';
  }
}

function renderManufacturerPartApiDiscovery(items) {
  const body = document.getElementById('manufacturerPartApiDiscoveryBody');
  if (!body) return;
  if (!Array.isArray(items) || !items.length) {
    body.innerHTML = '<tr><td colspan="5" class="empty">No relevant API members found.</td></tr>';
    return;
  }

  const sorted = [...items].sort((a, b) => asNumber(getValue(b, 'score', getValue(b, 'Score', 0)), 0) - asNumber(getValue(a, 'score', getValue(a, 'Score', 0)), 0)).slice(0, 160);
  body.innerHTML = sorted.map((item, index) => `
    <tr>
      <td>${escapeHtml(shortTypeName(getValue(item, 'typeName', getValue(item, 'TypeName', ''))))}</td>
      <td>${escapeHtml(getValue(item, 'memberName', getValue(item, 'MemberName', '')))}</td>
      <td>${escapeHtml(getValue(item, 'signature', getValue(item, 'Signature', '')))}</td>
      <td>${escapeHtml(getValue(item, 'score', getValue(item, 'Score', '')))}</td>
      <td><button type="button" class="ghost tiny api-test-btn" data-index="${index}">Test</button></td>
    </tr>`).join('');

  body.querySelectorAll('.api-test-btn').forEach(button => {
    button.addEventListener('click', () => {
      const item = sorted[asNumber(button.dataset.index, 0)];
      testManufacturerPartApiCall({
        typeName: getValue(item, 'typeName', getValue(item, 'TypeName', '')),
        memberName: getValue(item, 'memberName', getValue(item, 'MemberName', '')),
        testMode: 'safeReflection'
      }).catch(err => showToast(err.message));
    });
  });
}

async function testManufacturerPartApiCall(payload) {
  const output = document.getElementById('manufacturerPartApiTestOutput');
  if (output) output.textContent = 'Running API test...';
  const result = await send('testManufacturerPartApiCall', payload || {});
  if (output) output.textContent = formatManufacturerPartApiTestResult(result);
  return result;
}

function formatManufacturerPartApiTestResult(result) {
  const lines = [
    `called=${getValue(result, 'called', getValue(result, 'Called', false))}`,
    `success=${getValue(result, 'success', getValue(result, 'Success', false))}`,
    `scope=${getValue(result, 'scope', getValue(result, 'Scope', ''))}`,
    `returnType=${getValue(result, 'returnType', getValue(result, 'ReturnType', ''))}`,
    `returnedObjectType=${getValue(result, 'returnedObjectType', getValue(result, 'ReturnedObjectType', ''))}`,
    `errorCode=${getValue(result, 'errorCode', getValue(result, 'ErrorCode', ''))}`,
    `count=${getValue(result, 'count', getValue(result, 'Count', -1))}`,
    `arrayLength=${getValue(result, 'arrayLength', getValue(result, 'ArrayLength', 0))}`,
    `message=${getValue(result, 'message', getValue(result, 'Message', ''))}`,
    `exception=${getValue(result, 'exception', getValue(result, 'Exception', ''))}`
  ];
  const firstItems = getValue(result, 'firstItems', getValue(result, 'FirstItems', []));
  if (Array.isArray(firstItems) && firstItems.length) {
    lines.push('');
    lines.push('firstItems:');
    firstItems.slice(0, 10).forEach(item => {
      lines.push(`${getValue(item, 'manufacturer', getValue(item, 'Manufacturer', ''))} | ${getValue(item, 'reference', getValue(item, 'Reference', ''))} | ${getValue(item, 'description', getValue(item, 'Description', ''))} | ${getValue(item, 'classification', getValue(item, 'Classification', ''))}`);
    });
  }
  const members = getValue(result, 'availableMembers', getValue(result, 'AvailableMembers', []));
  if (Array.isArray(members) && members.length) {
    lines.push('');
    lines.push('availableMembers:');
    lines.push(...members.slice(0, 80));
  }
  return lines.join('\n');
}

function shortTypeName(typeName) {
  const text = String(typeName || '');
  return text.replace(/^EwAPI\./, '');
}

function applyManufacturerPart(item) {
  const slot = (state.currentComponentSlots || []).find(value => String(value.slotKey) === String(state.partPickerSlotKey));
  if (!slot || !item) return;
  const payload = {
    manufacturer: getValue(item, 'Manufacturer', getValue(item, 'manufacturer', '')),
    reference: getValue(item, 'Reference', getValue(item, 'reference', '')),
    description: getValue(item, 'Description', getValue(item, 'description', '')),
    classification: getValue(item, 'Classification', getValue(item, 'classification', '')),
    classificationPath: getValue(item, 'ClassificationPath', getValue(item, 'classificationPath', '')),
    source: 'TEW_CATALOG'
  };

  send('applyManufacturerPartFromLibrary', payload).then(result => {
    const selected = getValue(result, 'item', getValue(result, 'Item', payload));
    const part = {
      manufacturer: getValue(selected, 'Manufacturer', getValue(selected, 'manufacturer', '')),
      reference: getValue(selected, 'Reference', getValue(selected, 'reference', '')),
      description: getValue(selected, 'Description', getValue(selected, 'description', '')),
      classification: getValue(selected, 'Classification', getValue(selected, 'classification', ''))
    };

    applyPartToSlot(slot, part, 'TEW_CATALOG');
    closePartPicker();
    showToast(part.reference ? 'Manufacturer part selected.' : 'Manufacturer selected. No reference was provided.');
  }).catch(err => {
    document.getElementById('partPickerStatus').textContent = err.message || 'Could not apply manufacturer part.';
  });
}

function importManufacturerPartFromSlot(targetSlotKey, sourceSlotKey) {
  const target = (state.currentComponentSlots || []).find(value => String(value.slotKey) === String(targetSlotKey));
  const source = (state.currentComponentSlots || []).find(value => String(value.slotKey) === String(sourceSlotKey));
  const sourcePart = getSlotPart(source);
  if (!target || !source || !sourcePart) {
    showToast('Could not import from the selected component.');
    return;
  }

  applyPartToSlot(target, {
    manufacturer: sourcePart.manufacturer || '',
    reference: sourcePart.reference || '',
    description: sourcePart.description || '',
    classification: sourcePart.classification || ''
  }, 'manufacturer-part-import');
  showToast('Manufacturer part imported.');
}

function applyPartToSlot(slot, part, source) {
  if (!slot || !part) return;
  const manufacturer = part.manufacturer || '';
  const reference = part.reference || '';
  const description = part.description || '';
  const classification = part.classification || '';

  updateVariableValue(slot.manufacturerVariableName, manufacturer);

  let referenceVariableName = slot.referenceVariableName;
  if (!referenceVariableName && reference) {
    referenceVariableName = inferReferenceVariableName(slot);
    ensureMacroVariable(referenceVariableName, reference, source, 'Auto-added manufacturer part reference variable. The macro must use this exact variable in the manufacturer-part reference field for SWE to apply the part.');
  } else {
    updateVariableValue(referenceVariableName, reference);
  }

  const slotIndex = (state.currentComponentSlots || []).findIndex(value => String(value.slotKey) === String(slot.slotKey));
  if (slotIndex >= 0) {
    state.currentComponentSlots[slotIndex] = Object.assign({}, slot, {
      manufacturerValue: manufacturer,
      referenceVariableName: referenceVariableName || slot.referenceVariableName,
      referenceValue: reference,
      hasReferenceVariable: Boolean(referenceVariableName || slot.referenceVariableName),
      selectedPart: { manufacturer, reference, description, classification }
    });
  }

  collectMacroVariables();
  renderMacroVariables({ variables: state.currentMacroVariables });
  renderManufacturerParts();
  buildAndRenderComponentSlots().catch(err => setManufacturerPartsStatus(err.message, 'error'));
}

function inferReferenceVariableName(slot) {
  const manufacturerName = String(slot?.manufacturerVariableName || '').trim();
  const slotIndex = asNumber(slot?.slotIndex, 0);
  const index = slotIndex > 0 ? String(slotIndex) : '';
  if (/FABRICANTE/i.test(manufacturerName)) {
    return `%REFERENCIA${index}%`;
  }
  return `%MANUFPART${index}%`;
}

function ensureMacroVariable(variableName, value, source = 'manual', warning = '') {
  if (!variableName) return;
  const existing = (state.currentMacroVariables || []).find(item => String(getValue(item, 'name', getValue(item, 'Name', ''))).toUpperCase() === String(variableName).toUpperCase());
  if (existing) {
    existing.value = value || '';
    return;
  }
  state.currentMacroVariables = state.currentMacroVariables || [];
  state.currentMacroVariables.push({
    name: variableName,
    value: value || '',
    source,
    entityType: '',
    handle: '',
    layer: '',
    line: 0,
    isSavedOnly: true,
    warning
  });
}

function updateVariableValue(variableName, value) {
  if (!variableName) return;
  const variable = (state.currentMacroVariables || []).find(item => String(getValue(item, 'name', getValue(item, 'Name', ''))).toUpperCase() === String(variableName).toUpperCase());
  if (variable) {
    variable.value = value || '';
  }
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
  const pageMark = pageMode === 'existing'
    ? asNumber(document.getElementById('modalExistingPage').value, 0)
    : 0;
  const pageTag = pageMode === 'existing'
    ? String(pageMark || '').padStart(2, '0')
    : '';
  const pageDescription = pageMode === 'existing'
    ? document.getElementById('modalPageDescription').value
    : document.getElementById('modalPageDescription').value.trim();
  const placementMode = getPlacementMode();
  const manualPosition = placementMode === 'manual';
  const selectedPageForPayload = getSelectedProjectPage();
  const selectedPageDwgPath = getValue(selectedPageForPayload, 'pageDwgPath', getValue(selectedPageForPayload, 'PageDwgPath', getValue(selectedPageForPayload, 'DwgPath', getValue(selectedPageForPayload, 'dwgPath', getValue(selectedPageForPayload, 'FilePath', getValue(selectedPageForPayload, 'filePath', ''))))));
  const explicitPageFileId = asNumber(getValue(selectedPageForPayload, 'fileId', getValue(selectedPageForPayload, 'FileId', getValue(selectedPageForPayload, 'pageFileId', getValue(selectedPageForPayload, 'PageFileId', 0)))), 0);
  if (pageMode === 'existing' && pageMark <= 0) {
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
  if (placementMode === 'sql-bus-alignment' && !(await prepareMotorStarterBusbarSubmit())) {
    return;
  }
  const quantity = Math.max(1, Math.floor(asNumber(document.getElementById('modalQuantity').value, 1)));
  const planValidation = validateSelectedPlacementPlanForSave(state.overflowHandlingMode || 'current', quantity);
  if (!planValidation.valid) {
    showToast(planValidation.message);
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
    positionMode: placementMode,
    placementSource: placementMode === 'sql-bus-alignment' ? 'sql-server' : (manualPosition ? 'manual' : ''),
    positionX: asNumber(document.getElementById('modalPositionX').value, 20),
    positionY: asNumber(document.getElementById('modalPositionY').value, 20),
    pageMode,
    pageMark,
    pageTag,
    pageFileType: asNumber(document.getElementById('modalFileType').value, 0),
    pageDescription,
    projectId: asNumber(getValue(state.sweProject, 'id', getValue(state.sweProject, 'Id', 0)), 0),
    pageFileId: explicitPageFileId || inferPageFileIdFromPath(selectedPageDwgPath),
    pageDwgPath: selectedPageDwgPath,
    bookMark: 1,
    bookDescription: 'Default',
    quantity,
    sqlPlacementOffsetX: asNumber(document.getElementById('sqlPlacementOffsetX')?.value, 0),
    sqlPlacementOffsetY: asNumber(document.getElementById('sqlPlacementOffsetY')?.value, 0),
    sqlQuantityOverflowMode: getSqlOverflowTargetPagePayload().mode,
    sqlQuantityOverflowTargetPageMark: getSqlOverflowTargetPagePayload().targetPageMark,
    sqlQuantityOverflowTargetPageTag: getSqlOverflowTargetPagePayload().targetPageTag,
    sqlQuantityOverflowTargetPageDescription: getSqlOverflowTargetPagePayload().targetPageDescription,
    sqlPlacementDiagnosticJson: placementMode === 'sql-bus-alignment' ? '' : (state.sqlPlacementDiagnostic ? JSON.stringify(state.sqlPlacementDiagnostic) : ''),
    allowSqlPlacementFallback: false,
    overflowHandlingMode: placementMode === 'sql-bus-alignment' ? 'current' : (state.overflowHandlingMode || 'current'),
    selectedPlacementPlan: placementMode === 'sql-bus-alignment' ? [] : (state.selectedPageLayoutPreviewPlan || []),
    selectedPlacementPlanVersion: placementMode === 'sql-bus-alignment' ? '' : (state.selectedPlacementPlanVersion || ''),
    selectedPlacementPlanGeneratedAt: placementMode === 'sql-bus-alignment' ? '' : (state.selectedPlacementPlanGeneratedAt || ''),
    macroVariables: collectMacroVariables()
  };
  if ((state.selectedPageLayoutPreviewPlan || []).length) {
    console.debug('[EXA] selectedPlacementPlan saved for future Excel Automation integration', {
      overflowHandlingMode: payload.overflowHandlingMode,
      selectedPlanItemCount: payload.selectedPlacementPlan.length,
      todo: 'Future step: Excel Automation export must consume selectedPlacementPlan to create/use additional pages.'
    });
  }

  if (state.currentMacroModalMode === 'edit') {
    await updateExistingMacro(payload);
    return;
  }

  const usesSelectedPlacementPlan = payload.overflowHandlingMode === 'split-pages' || payload.overflowHandlingMode === 'fit-current-page-adjusted';
  if (getInsertionMode() === 'replicate' && !usesSelectedPlacementPlan && payload.positionMode !== 'sql-bus-alignment') {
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
  if (payload.positionMode !== 'sql-bus-alignment') {
    payload.positionMode = 'auto';
  }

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
  const data = getValue(result, 'state', null);
  if (data && (data.circuits || data.Circuits)) {
    render(data);
  }
  showToast(result.success ? `Excel Automation completed. Imported macros moved to history: ${getValue(result, 'markedImported', 0)}.` : `Excel Automation returned: ${result.result || 'check the log'}`);
}

async function previewExcelAutomation() {
  document.getElementById('importLog').textContent = 'Generating Excel preview...';
  const result = await send('previewExcelAutomation');
  renderExcelPreview(result);
  const pendingCount = asNumber(getValue(result, 'pendingCount', 0), 0);
  document.getElementById('importLog').textContent = pendingCount > 0 ? 'Preview generated.' : 'No pending macros to write to Excel Automation.';
  showToast(pendingCount > 0 ? 'Excel preview updated.' : 'No pending macros to export.');
  return result;
}

function renderExcelPreview(result) {
  const rows = result.sheet1 || result.Sheet1 || [];
  const debugPath = getValue(result, 'debugFilePath', '');
  document.getElementById('previewPath').textContent = debugPath ? `Debug copy: ${debugPath}` : 'Preview generated.';
  renderExcelPlacementDiagnostics(getValue(result, 'placementDiagnostics', getValue(result, 'PlacementDiagnostics', [])) || []);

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

function renderExcelPlacementDiagnostics(diagnostics) {
  const panel = document.getElementById('excelPlacementDiagnosticPanel');
  const details = document.getElementById('excelPlacementDiagnosticDetails');
  if (!panel || !details) return;
  const sqlItems = (Array.isArray(diagnostics) ? diagnostics : []).filter(item => {
    const strategy = getValue(item, 'placementStrategy', getValue(item, 'PlacementStrategy', ''));
    const source = getValue(item, 'placementSource', getValue(item, 'PlacementSource', ''));
    return strategy === 'sql-bus-alignment' || source === 'sql-server';
  });
  if (!sqlItems.length) {
    panel.hidden = true;
    details.textContent = '';
    return;
  }

  panel.hidden = false;
  details.textContent = sqlItems.map(item => {
    const raw = getValue(item, 'sqlPlacementDiagnostic', getValue(item, 'SqlPlacementDiagnostic', ''));
    let parsed = null;
    try { parsed = raw ? JSON.parse(raw) : null; } catch { parsed = null; }
    const header = [
      `Macro: ${getValue(item, 'macroName', getValue(item, 'MacroName', ''))}`,
      `PlacementMode: ${getValue(item, 'placementStrategy', getValue(item, 'PlacementStrategy', ''))}`,
      `PlacementSource: ${getValue(item, 'placementSource', getValue(item, 'PlacementSource', ''))}`,
      `Exported: X=${getValue(item, 'positionX', getValue(item, 'PositionX', ''))} Y=${getValue(item, 'positionY', getValue(item, 'PositionY', ''))} Page=${getValue(item, 'pageMark', getValue(item, 'PageMark', ''))}`
    ].join('\n');
    return parsed ? `${header}\n${formatSqlPlacementDiagnostic(parsed)}` : header;
  }).join('\n\n---\n\n');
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
  document.getElementById('modalFileType').addEventListener('change', () => { renderPageOptions(); renderSqlOverflowTargetPageOptions(); });
  document.getElementById('insertNewPage').addEventListener('change', () => setPageMode('new'));
  document.getElementById('insertExistingPage').addEventListener('change', () => setPageMode('existing'));
  document.querySelectorAll('[data-page-mode]').forEach(button => {
    button.addEventListener('click', () => setPageMode(button.dataset.pageMode));
  });
  document.getElementById('modalExistingPage').addEventListener('change', () => {
    syncSelectedPageDescription();
    recalculateModalPlacement();
  });
  document.getElementById('manualPositionToggle').addEventListener('change', () => {
    setPlacementMode(document.getElementById('manualPositionToggle').checked ? 'manual' : 'auto');
  });
  document.getElementById('placementModeSelect').addEventListener('change', event => {
    setPlacementMode(event.target.value);
  });
  const motorStarterBusbarToggle = document.getElementById('motorStarterBusbarToggle');
  if (motorStarterBusbarToggle) {
    motorStarterBusbarToggle.addEventListener('change', event => {
      setPlacementMode(event.target.checked ? 'sql-bus-alignment' : 'auto');
      if (event.target.checked) {
        diagnoseSqlBusPlacement().catch(err => showToast(err.message));
      }
    });
  }
  document.getElementById('modalMacroId').addEventListener('change', recalculateModalPlacement);
  document.getElementById('modalMacroName').addEventListener('change', recalculateModalPlacement);
  document.getElementById('modalPositionX').addEventListener('input', recalculateModalPlacement);
  document.getElementById('modalPositionY').addEventListener('input', recalculateModalPlacement);
  document.getElementById('sqlPlacementOffsetX').addEventListener('input', () => diagnoseSqlBusPlacement().catch(err => showToast(err.message)));
  document.getElementById('sqlPlacementOffsetY').addEventListener('input', () => diagnoseSqlBusPlacement().catch(err => showToast(err.message)));
  document.getElementById('sqlQuantityOverflowMode').addEventListener('change', () => {
    updateSqlOverflowFields();
    diagnoseSqlBusPlacement().catch(err => showToast(err.message));
  });
  document.getElementById('sqlQuantityOverflowTargetPage').addEventListener('change', () => diagnoseSqlBusPlacement().catch(err => showToast(err.message)));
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
      pendingCircuits().forEach(c => state.selectedIds.add(String(getValue(c, 'Id'))));
    }
    renderMacroList();
    renderCircuitTable();
  });

  document.getElementById('previewExcelBtn').addEventListener('click', () => previewExcelAutomation().catch(err => showToast(err.message)));
  document.getElementById('importBtn').addEventListener('click', () => importToSwe().catch(err => showToast(err.message)));
  document.getElementById('configurationsForm').addEventListener('submit', event => saveConfigurations(event).catch(err => showToast(err.message)));
  document.getElementById('validateConfigurationsBtn').addEventListener('click', () => validateConfigurations().catch(err => showToast(err.message)));
  const validateTitleBlockBtn = document.getElementById('validateTitleBlockBtn');
  if (validateTitleBlockBtn) {
    validateTitleBlockBtn.addEventListener('click', () => validateTitleBlock().catch(err => showToast(err.message)));
  }
  const refreshLayoutPreviewBtn = document.getElementById('refreshLayoutPreviewBtn');
  if (refreshLayoutPreviewBtn) {
    refreshLayoutPreviewBtn.addEventListener('click', () => {
      console.debug('[EXA Preview Debug] refresh clicked', {
        modalMacroId: document.getElementById('modalMacroId')?.value,
        modalMacroName: document.getElementById('modalMacroName')?.value,
        hasCurrentMacroAnalysis: !!state.currentMacroAnalysis,
        currentMacroAnalysis: state.currentMacroAnalysis,
        selectedPlacementPlan: state.selectedPlacementPlan
      });
      generatePageLayoutPreviewFromCurrentAnalysis(true).catch(err => showToast(err.message));
    });
  }
  const diagnoseBusAlignmentBtn = document.getElementById('diagnoseBusAlignmentBtn');
  if (diagnoseBusAlignmentBtn) {
    diagnoseBusAlignmentBtn.addEventListener('click', () => diagnoseBusWireAlignment().catch(err => showToast(err.message)));
  }
  const diagnosePageDrawingPathBtn = document.getElementById('diagnosePageDrawingPathBtn');
  if (diagnosePageDrawingPathBtn) {
    diagnosePageDrawingPathBtn.addEventListener('click', () => diagnosePageDrawingPath().catch(err => showToast(err.message)));
  }
  const auditProjectRstSqlBusBtn = document.getElementById('auditProjectRstSqlBusBtn');
  if (auditProjectRstSqlBusBtn) {
    auditProjectRstSqlBusBtn.addEventListener('click', () => auditProjectRstSqlBus().catch(err => showToast(err.message)));
  }
  const diagnoseSqlPlacementBtn = document.getElementById('diagnoseSqlPlacementBtn');
  if (diagnoseSqlPlacementBtn) {
    diagnoseSqlPlacementBtn.addEventListener('click', () => diagnoseSqlBusPlacement().catch(err => showToast(err.message)));
  }
  const calibrateSqlMacroAnchorsBtn = document.getElementById('calibrateSqlMacroAnchorsBtn');
  if (calibrateSqlMacroAnchorsBtn) {
    calibrateSqlMacroAnchorsBtn.addEventListener('click', () => calibrateSqlBusMacroAnchors().catch(err => showToast(err.message)));
  }
  const applyBusAlignmentSuggestionBtn = document.getElementById('applyBusAlignmentSuggestionBtn');
  if (applyBusAlignmentSuggestionBtn) {
    applyBusAlignmentSuggestionBtn.addEventListener('click', () => applyBusAlignmentSuggestion().catch(err => showToast(err.message)));
  }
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
  const macroDiagnoseBtn = document.getElementById('macroDiagnoseBtn');
  if (macroDiagnoseBtn) {
    macroDiagnoseBtn.addEventListener('click', () => diagnoseCurrentMacro().catch(err => showToast(err.message)));
  }
  const groupManufacturerSymbolsToggle = document.getElementById('groupManufacturerSymbolsToggle');
  if (groupManufacturerSymbolsToggle) {
    groupManufacturerSymbolsToggle.addEventListener('change', event => {
      state.groupManufacturerSymbols = event.target.checked === true;
      renderManufacturerParts();
    });
  }
  document.getElementById('closePartPickerModal').addEventListener('click', closePartPicker);
  document.getElementById('cancelPartPickerBtn').addEventListener('click', closePartPicker);
  document.getElementById('partSearchBtn').addEventListener('click', () => searchManufacturerParts().catch(err => {
    document.getElementById('partPickerStatus').textContent = err.message;
  }));
  ['partSearchQuery', 'partSearchManufacturer', 'partSearchClassification'].forEach(id => {
    const input = document.getElementById(id);
    if (input) {
      input.addEventListener('input', scheduleManufacturerPartLibrarySearch);
    }
  });
  const partPrevPageBtn = document.getElementById('partPrevPageBtn');
  if (partPrevPageBtn) {
    partPrevPageBtn.addEventListener('click', () => {
      state.partLibrary.page = Math.max(1, state.partLibrary.page - 1);
      searchManufacturerParts().catch(err => {
        document.getElementById('partPickerStatus').textContent = err.message;
      });
    });
  }
  const partNextPageBtn = document.getElementById('partNextPageBtn');
  if (partNextPageBtn) {
    partNextPageBtn.addEventListener('click', () => {
      state.partLibrary.page += 1;
      searchManufacturerParts().catch(err => {
        document.getElementById('partPickerStatus').textContent = err.message;
      });
    });
  }
  document.getElementById('openSwePartLibraryBtn').addEventListener('click', () => openSwePartLibrary().catch(err => {
    document.getElementById('partPickerStatus').textContent = err.message;
  }));
  const apiDiscoveryPanel = document.getElementById('manufacturerPartApiDiscoveryPanel');
  if (apiDiscoveryPanel && !API_DEBUG_MODE) {
    apiDiscoveryPanel.hidden = true;
    apiDiscoveryPanel.style.display = 'none';
  }
  const discoverManufacturerPartApiBtn = document.getElementById('discoverManufacturerPartApiBtn');
  if (discoverManufacturerPartApiBtn) {
    discoverManufacturerPartApiBtn.addEventListener('click', () => discoverManufacturerPartApi().catch(err => showToast(err.message)));
  }
  document.querySelectorAll('.api-fixed-test-btn').forEach(button => {
    button.addEventListener('click', () => testManufacturerPartApiCall({
      testName: button.dataset.testName || ''
    }).catch(err => showToast(err.message)));
  });
}

bindEvents();
autoDetectActiveProject();
