using System;
using System.Collections.Generic;
using System.Data.SQLite;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using System.Web.Script.Serialization;
using Automation_API.Comandos;
using Automation_API.Domain;
using EwAPI;

namespace Automation_API.Services
{
    public class ExaBridge
    {
        private readonly string excelFilePath;
        private readonly IEwApplicationX application;
        private readonly JavaScriptSerializer serializer;
        private IEwDialogProjectManagerX projectManagerDialog;
        private HashSet<int> projectIdsBeforeProjectManager;
        private DateTime projectManagerStartedAt;
        private string projectManagerMode;

        public ExaBridge(string excelFilePath, IEwApplicationX application)
        {
            this.excelFilePath = excelFilePath;
            this.application = application;
            serializer = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };
        }

        public string Handle(string requestJson)
        {
            BridgeResponse response;
            BridgeRequest request = null;

            try
            {
                request = serializer.Deserialize<BridgeRequest>(requestJson);
                if (request == null || string.IsNullOrWhiteSpace(request.Action))
                {
                    throw new InvalidOperationException("Action was not provided by the interface.");
                }

                object payload = Dispatch(request);
                response = BridgeResponse.Ok(request.RequestId, request.Action, payload);
            }
            catch (Exception ex)
            {
                response = BridgeResponse.Fail(request == null ? null : request.RequestId, request == null ? null : request.Action, ex.Message);
            }

            return serializer.Serialize(response);
        }

        public static string ToJavaScriptString(string value)
        {
            if (value == null)
            {
                return "null";
            }

            return new JavaScriptSerializer().Serialize(value);
        }

        private object Dispatch(BridgeRequest request)
        {
            switch ((request.Action ?? string.Empty).Trim())
            {
                case "createProject":
                    return CreateProject();
                case "modifyProject":
                    return ModifyProject();
                case "detectActiveProject":
                    return DetectActiveProject();
                case "pollProjectManager":
                    return PollProjectManager();
                case "cancelProjectManager":
                    return CancelProjectManager();
                case "importProjectArchive":
                    return ImportProjectArchive();
                case "getState":
                    return GetState();
                case "getProjectPages":
                    return GetProjectPages();
                case "generatePageLayoutPreview":
                    return GeneratePageLayoutPreview(request.Payload);
                case "diagnoseBusWireAlignment":
                    return DiagnoseBusWireAlignment(request.Payload);
                case "diagnoseMotorStarterFeederPattern":
                    return DiagnoseMotorStarterFeederPattern(request.Payload);
                case "diagnoseSqlBusPlacement":
                    return DiagnoseSqlBusPlacement(request.Payload);
                case "calibrateSqlBusMacroAnchors":
                    return CalibrateSqlBusMacroAnchors(request.Payload);
                case "resolvePageDrawingPath":
                    return ResolvePageDrawingPath(request.Payload);
                case "discoverPageDrawingApi":
                    return DiscoverPageDrawingApi();
                case "getUserConfigurations":
                    return GetUserConfigurations();
                case "saveUserConfigurations":
                    return SaveUserConfigurations(request.Payload);
                case "validateUserConfigurations":
                    return ValidateUserConfigurations(request.Payload);
                case "analyzeMacroGeometry":
                case "analyzeSelectedMacroGeometry":
                    return AnalyzeMacroGeometry(request.Payload);
                case "analyzeMacroVariables":
                    return AnalyzeMacroVariables(request.Payload);
                case "diagnoseMacro":
                    return DiagnoseMacro(request.Payload);
                case "auditRstDetection":
                    return AuditRstDetection(request.Payload);
                case "auditProjectRstSqlBus":
                    return AuditProjectRstSqlBus(request.Payload);
                case "diagnoseSymbolPreview":
                    return DiagnoseSymbolPreview(request.Payload);
                case "generateSymbolPreview":
                    return GenerateSymbolPreview(request.Payload);
                case "buildMacroComponentSlots":
                    return BuildMacroComponentSlots(request.Payload);
                case "searchManufacturerParts":
                    return SearchManufacturerParts(request.Payload);
                case "searchManufacturerPartLibrary":
                    return SearchManufacturerPartLibrary(request.Payload);
                case "getManufacturerPartLibraryFacets":
                    return GetManufacturerPartLibraryFacets(request.Payload);
                case "applyManufacturerPartFromLibrary":
                    return ApplyManufacturerPartFromLibrary(request.Payload);
                case "discoverManufacturerPartApi":
                    return DiscoverManufacturerPartApi();
                case "testManufacturerPartApiCall":
                    return TestManufacturerPartApiCall(request.Payload);
                case "testManufacturerCatalogConnection":
                    return TestManufacturerCatalogConnection();
                case "openManufacturerPartLibrary":
                    return OpenManufacturerPartLibrary();
                case "saveProject":
                    return SaveProject(request.Payload);
                case "addCircuit":
                    return AddCircuit(request.Payload);
                case "replicateMacroPlacement":
                    return ReplicateMacroPlacement(request.Payload);
                case "updateCircuit":
                    return UpdateCircuit(request.Payload);
                case "removeCircuit":
                    return RemoveCircuit(request.Payload);
                case "duplicateCircuit":
                    return DuplicateCircuit(request.Payload);
                case "importToSwe":
                    return ImportToSwe();
                case "previewExcelAutomation":
                    return PreviewExcelAutomation();
                case "addMacroFromSwe":
                    return AddMacroFromSwe(request.Payload);
                case "addMultipleMacrosFromSwe":
                    return AddMacroFromSwe(request.Payload);
                case "selectMacroFromSwe":
                    return SelectMacroFromSwe();
                default:
                    throw new InvalidOperationException("Unsupported action: " + request.Action);
            }
        }

        private object CreateProject()
        {
            return BeginProjectManagerFlow(
                "create",
                "Use the SOLIDWORKS Electrical Project Manager to create a new project. Click New, choose the template/language/properties, open the project, then return to EXA."
            );
        }

        private object ModifyProject()
        {
            return BeginProjectManagerFlow(
                "modify",
                "Use the SOLIDWORKS Electrical Project Manager to select/open a project, then return to EXA."
            );
        }

        private object BeginProjectManagerFlow(string mode, string instruction)
        {
            EnsureApplication();

            projectManagerMode = mode;
            projectManagerStartedAt = DateTime.Now;
            projectIdsBeforeProjectManager = GetProjectIdSnapshot();

            EwErrorCode errorCode;
            projectManagerDialog = application.getEwDialogProjectManager(out errorCode);
            EnsureNoError(errorCode, "Could not open the SOLIDWORKS Electrical project manager.");

            if (projectManagerDialog == null)
            {
                throw new InvalidOperationException("SOLIDWORKS Electrical did not return the project manager dialog.");
            }

            EwErrorCode showResult = projectManagerDialog.show();
            EnsureNoError(showResult, "The SOLIDWORKS Electrical project manager returned an error.");

            object resolved = ResolveProjectAfterProjectManager("begin", false);
            if (IsProjectResolved(resolved))
            {
                return resolved;
            }

            return new
            {
                success = true,
                waitingForProject = true,
                mode = mode,
                instruction = instruction,
                result = showResult.ToString(),
                message = mode == "create"
                    ? "Project Manager opened. Create and open the project in SOLIDWORKS Electrical. EXA will continue automatically when it detects the project."
                    : "Project Manager opened. Select/open the project in SOLIDWORKS Electrical. EXA will continue automatically when it detects the project."
            };
        }

        private object PollProjectManager()
        {
            EnsureApplication();
            return ResolveProjectAfterProjectManager("poll", true);
        }

        private object CancelProjectManager()
        {
            try
            {
                if (projectManagerDialog != null)
                {
                    projectManagerDialog.close();
                }
            }
            catch
            {
            }

            projectManagerDialog = null;
            projectIdsBeforeProjectManager = null;
            projectManagerMode = null;

            return new
            {
                success = true,
                canceled = true
            };
        }

        private object DetectActiveProject()
        {
            EnsureApplication();

            object resolved = ResolveCurrentProjectOnly("auto-detect");
            if (IsProjectResolved(resolved))
            {
                return resolved;
            }

            return new
            {
                success = false,
                projectDetected = false,
                canceled = true,
                message = "No active SOLIDWORKS Electrical project was detected. Open or create a project in Project Manager, then return to EXA."
            };
        }

        private object ResolveProjectAfterProjectManager(string source, bool includeWaitingPayload)
        {
            // 1) First try the native Project Manager selection. This is the most reliable when
            // the user chooses a project in the SWE Project Manager dialog.
            int selectedProjectId;
            string selectedDebug = "not-available";
            if (TryGetSelectedProjectIdFromDialog(out selectedProjectId, out selectedDebug))
            {
                return OpenAndReturnProject(selectedProjectId, "project-manager-selection", selectedDebug);
            }

            // 2) Then try the current project. Some SWE versions do not return a selected ID,
            // but the opened project may be available as current after the dialog action.
            object current = ResolveCurrentProjectOnly("current-project");
            if (IsProjectResolved(current))
            {
                TryCloseProjectManagerDialog();
                projectManagerDialog = null;
                projectIdsBeforeProjectManager = null;
                projectManagerMode = null;
                return current;
            }

            // 3) For Create Project, compare project list before/after Project Manager.
            // If a new project appeared, use it.
            int newProjectId;
            string newProjectName;
            if (TryFindNewProjectCreatedAfterDialog(out newProjectId, out newProjectName))
            {
                return OpenAndReturnProject(newProjectId, "new-project-diff", newProjectName);
            }

            if (!includeWaitingPayload)
            {
                return new
                {
                    success = false,
                    projectDetected = false,
                    canceled = true,
                    source = source,
                    selectedDebug = selectedDebug
                };
            }

            TimeSpan elapsed = DateTime.Now - projectManagerStartedAt;
            return new
            {
                success = true,
                waitingForProject = true,
                projectDetected = false,
                mode = projectManagerMode,
                source = source,
                elapsedSeconds = (int)elapsed.TotalSeconds,
                selectedDebug = selectedDebug,
                message = "Waiting for a project selected/opened in SOLIDWORKS Electrical Project Manager."
            };
        }

        private object ResolveCurrentProjectOnly(string source)
        {
            ActiveProjectInfo info = FindBestActiveProjectInfo(source);

            if (info != null && (info.ProjectId > 0 || info.ProjectObject != null))
            {
                return new
                {
                    success = true,
                    projectDetected = true,
                    projectId = info.ProjectId,
                    projectName = string.IsNullOrWhiteSpace(info.ProjectName) ? "Active project" : info.ProjectName,
                    source = info.Source,
                    debug = info.Debug
                };
            }

            return new
            {
                success = false,
                projectDetected = false,
                source = source,
                debug = "No current project, no opened project from project list, and no current document project were detected."
            };
        }

        private bool IsProjectResolved(object value)
        {
            if (value == null)
            {
                return false;
            }

            string json = serializer.Serialize(value);
            return json.IndexOf("\"projectDetected\":true", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private object OpenAndReturnProject(int projectId, string source, string debugInfo)
        {
            if (projectId <= 0)
            {
                return new
                {
                    success = false,
                    projectDetected = false,
                    source = source,
                    debug = debugInfo
                };
            }

            EwErrorCode openResult = application.openEwProjectID(projectId);
            if (openResult != EwErrorCode.EW_NO_ERROR)
            {
                // In some cases the project is already opened by the native Project Manager.
                // Do not fail immediately; try to resolve it from the project manager/current state.
                IEwProjectX alreadyOpen = TryGetCurrentProject();
                if (SafeGetProjectId(alreadyOpen) != projectId)
                {
                    IEwProjectX found = TryFindProjectById(projectId);
                    string fallbackName = SafeGetProjectName(found);
                    string closeWarning = TryCloseProjectManagerDialog();
                    projectManagerDialog = null;
                    projectIdsBeforeProjectManager = null;
                    projectManagerMode = null;
                    return new
                    {
                        success = true,
                        projectDetected = true,
                        projectId = projectId,
                        projectName = string.IsNullOrWhiteSpace(fallbackName) ? "SWE project" : fallbackName,
                        source = source,
                        openResult = openResult.ToString(),
                        warning = "Project was detected, but openEwProjectID returned: " + openResult.ToString(),
                        projectManagerCloseWarning = closeWarning,
                        debug = debugInfo
                    };
                }
            }

            IEwProjectX project = TryFindProjectById(projectId) ?? TryGetCurrentProject();
            string projectName = SafeGetProjectName(project);
            string managerCloseWarning = TryCloseProjectManagerDialog();

            projectManagerDialog = null;
            projectIdsBeforeProjectManager = null;
            projectManagerMode = null;

            return new
            {
                success = true,
                projectDetected = true,
                projectId = projectId,
                projectName = string.IsNullOrWhiteSpace(projectName) ? "SWE project" : projectName,
                source = source,
                openResult = openResult.ToString(),
                projectManagerCloseWarning = managerCloseWarning,
                debug = debugInfo
            };
        }

        private string TryCloseProjectManagerDialog()
        {
            if (projectManagerDialog == null)
            {
                return string.Empty;
            }

            try
            {
                projectManagerDialog.close();
                return string.Empty;
            }
            catch (Exception ex)
            {
                return "Project selected, but Project Manager could not be closed automatically: " + ex.Message;
            }
        }

        private object ImportProjectArchive()
        {
            EnsureApplication();

            using (OpenFileDialog dialog = new OpenFileDialog())
            {
                dialog.Title = "Import SOLIDWORKS Electrical Project";
                dialog.Filter = "SOLIDWORKS Electrical archives (*.tewzip;*.proj.tewzip)|*.tewzip;*.proj.tewzip|All files (*.*)|*.*";
                dialog.Multiselect = false;
                dialog.CheckFileExists = true;

                if (dialog.ShowDialog() != DialogResult.OK)
                {
                    return new
                    {
                        canceled = true
                    };
                }

                IEwProjectManagerX projectManager = GetProjectManager();
                EwErrorCode errorCode;
                object imported = projectManager.unarchive(dialog.FileName, true, out errorCode);
                EnsureNoError(errorCode, "SOLIDWORKS Electrical could not import the selected project archive.");

                int projectId;
                EwErrorCode openResult = EwErrorCode.EW_NO_ERROR;
                bool opened = TryExtractProjectId(imported, out projectId);
                if (opened)
                {
                    openResult = application.openEwProjectID(projectId);
                    EnsureNoError(openResult, "The project archive was imported, but the project could not be opened.");
                }

                return new
                {
                    success = true,
                    filePath = dialog.FileName,
                    importedProjectId = opened ? projectId : 0,
                    result = errorCode.ToString(),
                    openResult = openResult.ToString()
                };
            }
        }

        private object GetState()
        {
            EnsureStore();
            using (ExcelConfigurationStore store = new ExcelConfigurationStore(excelFilePath))
            {
                ProjectConfiguration project = store.LoadProjectConfiguration();
                List<CircuitConfiguration> circuits = store.ListCircuits();

                return new
                {
                    excelFilePath = excelFilePath,
                    applicationDataFolder = AppPaths.GetSavedApplicationDataFolder(),
                    project = project,
                    circuits = circuits,
                    summary = BuildSummary(project, circuits),
                    pages = BuildPageSummary(circuits),
                    sweProject = GetCurrentSweProjectInfo()
                };
            }
        }

        private object SaveProject(object payload)
        {
            ProjectDto dto = ConvertPayload<ProjectDto>(payload);

            using (ExcelConfigurationStore store = new ExcelConfigurationStore(excelFilePath))
            {
                ProjectConfiguration configuration = store.LoadProjectConfiguration();
                configuration.Name = string.IsNullOrWhiteSpace(dto.Name) ? "Padrao" : dto.Name.Trim();
                configuration.CommandVoltage = dto.CommandVoltage;
                configuration.PowerVoltage = dto.PowerVoltage;
                configuration.UpdatedAt = DateTime.Now;

                store.SaveProjectConfiguration(configuration);
                store.Save();
            }

            return GetState();
        }

        private object AddCircuit(object payload)
        {
            CircuitDto dto = ConvertPayload<CircuitDto>(payload);

            using (ExcelConfigurationStore store = new ExcelConfigurationStore(excelFilePath))
            {
                ProjectConfiguration project = store.LoadProjectConfiguration();
                ResolvePageSelection(dto);
                ValidateSelectedPlacementPlanForSave(dto);
                CircuitConfiguration circuit = ToCircuit(dto, project, null);
                SingleMacroPlacementPlan placement = IsSqlBusPlacementMode(dto)
                    ? (ApplySqlBusPlacementIfRequested(circuit, dto) ?? ApplyAutomaticPositionIfNeeded(store.ListCircuits(), circuit, dto))
                    : (ApplySelectedPlacementPlanHead(circuit) ?? ApplyAutomaticPositionIfNeeded(store.ListCircuits(), circuit, dto));
                store.AddCircuit(circuit);
                store.Save();
                return new
                {
                    state = GetState(),
                    placement = placement
                };
            }
        }

        private object ReplicateMacroPlacement(object payload)
        {
            CircuitDto dto = ConvertPayload<CircuitDto>(payload);
            int requestedQuantity = dto.Quantity <= 0 ? 1 : dto.Quantity;
            using (ExcelConfigurationStore store = new ExcelConfigurationStore(excelFilePath))
            {
                ProjectConfiguration project = store.LoadProjectConfiguration();
                ResolvePageSelection(dto);
                ValidateSelectedPlacementPlanForSave(dto);
                CircuitConfiguration template = ToCircuit(dto, project, null);
                if (IsSqlBusPlacementMode(dto))
                {
                    ApplySqlBusPlacementIfRequested(template, dto);
                    store.AddCircuit(template);
                    store.Save();
                    return new
                    {
                        status = "SUCCESS",
                        sqlBusPlacement = true,
                        insertedQuantity = 1,
                        skippedQuantity = 0,
                        remainingQuantity = 0,
                        state = GetState()
                    };
                }
                if (SelectedPlacementPlanValidator.RequiresSelectedPlan(template.OverflowHandlingMode))
                {
                    int insertedFromSelectedPlan = AddCircuitsFromSelectedPlacementPlan(store, template);
                    store.Save();
                    LogSelectedPlacementPlan("accepted-replicate", template, insertedFromSelectedPlan);
                    return new
                    {
                        status = "SUCCESS",
                        selectedPlacementPlan = true,
                        insertedQuantity = insertedFromSelectedPlan,
                        skippedQuantity = 0,
                        remainingQuantity = 0,
                        state = GetState()
                    };
                }

                MacroGeometryResult geometryResult = new MacroGeometryService().GetGeometryByMacroId(template.MacroId, template.MacroName);
                if (!geometryResult.Success || geometryResult.Geometry == null)
                {
                    ApplyAutomaticPositionIfNeeded(store.ListCircuits(), template, dto);
                    store.AddCircuit(template);
                    store.Save();
                    return new
                    {
                        status = "FALLBACK",
                        message = "Nao foi possivel analisar a geometria. A macro foi inserida com legacy-grid.",
                        state = GetState()
                    };
                }

                SmartPlacementEngine engine = new SmartPlacementEngine();
                PlacementPlan plan = engine.Plan(
                    ToMacroGeometryInput(geometryResult),
                    ToDomainUsableArea(ResolveSingleMacroUsableArea(geometryResult)),
                    requestedQuantity);
                plan.PageMark = template.PageMark;

                if (plan.Status == "NO_FIT")
                {
                    return new
                    {
                        status = plan.Status,
                        plan = plan,
                        requestedQuantity = requestedQuantity,
                        fittedQuantity = plan.FittedQuantity,
                        remainingQuantity = plan.RemainingQuantity,
                        message = string.Join(" ", plan.Warnings)
                    };
                }

                string action = string.IsNullOrWhiteSpace(dto.PartialFitDecision) ? string.Empty : dto.PartialFitDecision.Trim();
                if (plan.Status == "PARTIAL_FIT" && string.IsNullOrWhiteSpace(action))
                {
                    List<string> options = new List<string> { "split_to_next_page", "adjust_to_max_fit", "cancel" };
                    return new
                    {
                        status = "PARTIAL_FIT",
                        strategy = plan.Strategy,
                        plan = plan,
                        requestedQuantity = requestedQuantity,
                        fittedQuantity = plan.FittedQuantity,
                        maxFitOnCurrentPage = plan.FittedQuantity,
                        remainingQuantity = plan.RemainingQuantity,
                        reason = "Only " + plan.FittedQuantity.ToString(CultureInfo.InvariantCulture) + " macros fit horizontally on the selected page.",
                        suggestedOptions = options,
                        message = "Only " + plan.FittedQuantity.ToString(CultureInfo.InvariantCulture) + " of " + requestedQuantity.ToString(CultureInfo.InvariantCulture) + " macros fit horizontally on this page."
                    };
                }

                if (string.IsNullOrWhiteSpace(action))
                {
                    action = "insert_fit_only";
                }
                PlacementExecutionResult execution = new PlacementExecutionPlanner().PlanExecution(
                    ToMacroGeometryInput(geometryResult),
                    ToDomainUsableArea(ResolveSingleMacroUsableArea(geometryResult)),
                    template.PageMark,
                    requestedQuantity,
                    action);

                int inserted = 0;
                foreach (PageInsertionSummary page in execution.Pages)
                {
                    PlacementPlan pagePlan = engine.Plan(
                        ToMacroGeometryInput(geometryResult),
                        ToDomainUsableArea(ResolveSingleMacroUsableArea(geometryResult)),
                        page.InsertedQuantity);

                    foreach (PlacementItem item in pagePlan.Items)
                    {
                        CircuitConfiguration circuit = CloneCircuitForPlacement(template, inserted + 1, requestedQuantity);
                        ApplyPlacementItem(circuit, geometryResult.Geometry, item, pagePlan, page.PageId);
                        store.AddCircuit(circuit);
                        inserted++;
                    }
                }

                store.Save();
                return new
                {
                    status = execution.Status,
                    plan = plan,
                    execution = execution,
                    requestedQuantity = requestedQuantity,
                    insertedQuantity = inserted,
                    skippedQuantity = execution.SkippedQuantity,
                    remainingQuantity = execution.SkippedQuantity,
                    state = GetState()
                };
            }
        }

        private object UpdateCircuit(object payload)
        {
            CircuitDto dto = ConvertPayload<CircuitDto>(payload);
            if (string.IsNullOrWhiteSpace(dto.Id))
            {
                throw new InvalidOperationException("Circuit ID is required for editing.");
            }

            using (ExcelConfigurationStore store = new ExcelConfigurationStore(excelFilePath))
            {
                ProjectConfiguration project = store.LoadProjectConfiguration();
                CircuitConfiguration current = store.ListCircuits().FirstOrDefault(c => c.Id.ToString().Equals(dto.Id, StringComparison.OrdinalIgnoreCase));
                if (current == null)
                {
                    throw new InvalidOperationException("Circuit was not found for editing.");
                }

                ResolvePageSelection(dto);
                ValidateSelectedPlacementPlanForSave(dto);
                CircuitConfiguration updated = ToCircuit(dto, project, current.Id);
                List<CircuitConfiguration> existing = store.ListCircuits()
                    .Where(c => c.Id != current.Id)
                    .ToList();
                SingleMacroPlacementPlan placement = IsSqlBusPlacementMode(dto)
                    ? (ApplySqlBusPlacementIfRequested(updated, dto) ?? ApplyAutomaticPositionIfNeeded(existing, updated, dto))
                    : (ApplySelectedPlacementPlanHead(updated) ?? ApplyAutomaticPositionIfNeeded(existing, updated, dto));
                store.UpdateCircuit(updated);
                store.Save();
                return new
                {
                    state = GetState(),
                    placement = placement
                };
            }
        }

        private object RemoveCircuit(object payload)
        {
            IdDto dto = ConvertPayload<IdDto>(payload);
            Guid id = ParseGuid(dto.Id, "Invalid circuit ID.");

            using (ExcelConfigurationStore store = new ExcelConfigurationStore(excelFilePath))
            {
                store.RemoveCircuit(id);
                store.Save();
            }

            return GetState();
        }

        private object DuplicateCircuit(object payload)
        {
            DuplicateDto dto = ConvertPayload<DuplicateDto>(payload);
            Guid id = ParseGuid(dto.Id, "Invalid circuit ID for duplication.");
            int copies = dto.Copies <= 0 ? 1 : dto.Copies;

            using (ExcelConfigurationStore store = new ExcelConfigurationStore(excelFilePath))
            {
                List<CircuitConfiguration> circuits = store.ListCircuits();
                CircuitConfiguration source = circuits.FirstOrDefault(c => c.Id == id);
                if (source == null)
                {
                    throw new InvalidOperationException("Circuit was not found for duplication.");
                }

                for (int i = 1; i <= copies; i++)
                {
                    string identification = string.IsNullOrWhiteSpace(dto.NewIdentification)
                        ? source.CircuitIdentification + " - Copy " + i.ToString(CultureInfo.InvariantCulture)
                        : dto.NewIdentification + (copies > 1 ? " " + i.ToString(CultureInfo.InvariantCulture) : string.Empty);

                    CircuitConfiguration duplicated = new CircuitConfiguration
                    {
                        MacroName = source.MacroName,
                        MacroId = source.MacroId,
                        MacroType = source.MacroType,
                        CircuitIdentification = identification,
                        LoadPower = source.LoadPower,
                        PowerUnit = source.PowerUnit,
                        PhaseMode = source.PhaseMode,
                        PowerFactor = source.PowerFactor,
                        Voltage = source.Voltage,
                        Current = source.Current,
                        Manufacturer = source.Manufacturer,
                        ManufacturerPartReference = source.ManufacturerPartReference,
                        ComponentLibraryPath = source.ComponentLibraryPath,
                        CircuitDescription = source.CircuitDescription,
                        PositionX = source.PositionX,
                        PositionY = source.PositionY,
                        PageMark = source.PageMark,
                        PageTag = source.PageTag,
                        PageFileType = source.PageFileType,
                        PageMode = source.PageMode,
                        PageDescription = source.PageDescription,
                        BookMark = source.BookMark,
                        BookDescription = source.BookDescription,
                        MacroWidth = source.MacroWidth,
                        MacroHeight = source.MacroHeight,
                        MacroMinX = source.MacroMinX,
                        MacroMinY = source.MacroMinY,
                        MacroMaxX = source.MacroMaxX,
                        MacroMaxY = source.MacroMaxY,
                        PlacementStrategy = source.PlacementStrategy,
                        LayoutCategory = source.LayoutCategory,
                        PlacementSource = source.PlacementSource,
                        SqlPlacementOffsetX = source.SqlPlacementOffsetX,
                        SqlPlacementOffsetY = source.SqlPlacementOffsetY,
                        SqlPlacementDiagnosticJson = source.SqlPlacementDiagnosticJson,
                        Quantity = source.Quantity,
                        OverflowHandlingMode = source.OverflowHandlingMode,
                        SelectedPlacementPlan = CloneSelectedPlacementPlan(source.SelectedPlacementPlan),
                        SelectedPlacementPlanVersion = source.SelectedPlacementPlanVersion,
                        SelectedPlacementPlanGeneratedAt = source.SelectedPlacementPlanGeneratedAt,
                        ImportStatus = "Pending",
                        MacroVariables = CloneMacroVariables(source.MacroVariables)
                    };

                    ApplyAutomaticPositionIfNeeded(circuits, duplicated, new CircuitDto
                    {
                        MacroId = source.MacroId,
                        MacroName = source.MacroName,
                        PageMark = source.PageMark,
                        PositionX = source.PositionX + (dto.PositionXIncrement == 0 ? 120 : dto.PositionXIncrement) * i,
                        PositionY = source.PositionY + dto.PositionYIncrement * i
                    });
                    store.AddCircuit(duplicated);
                    circuits.Add(duplicated);
                }

                store.Save();
            }

            return GetState();
        }


        private object AddMacroFromSwe(object payload)
        {
            MacroSelectionDto dto = ConvertPayload<MacroSelectionDto>(payload);
            int quantity = dto.Quantity <= 0 ? 1 : dto.Quantity;

            MacroSelection selection = SelectMacroFromSweDialog();
            if (selection == null || selection.MacroIds.Count == 0)
            {
                return new { canceled = true };
            }

            using (ExcelConfigurationStore store = new ExcelConfigurationStore(excelFilePath))
            {
                ProjectConfiguration project = store.LoadProjectConfiguration();
                List<CircuitConfiguration> existing = store.ListCircuits();

                foreach (int macroId in selection.MacroIds)
                {
                    for (int copy = 0; copy < quantity; copy++)
                    {
                        int index = existing.Count + 1;
                        CircuitConfiguration circuit = new CircuitConfiguration
                        {
                            MacroId = macroId,
                            MacroName = string.IsNullOrWhiteSpace(selection.DisplayName) ? "Macro ID " + macroId.ToString(CultureInfo.InvariantCulture) : selection.DisplayName,
                            MacroType = string.IsNullOrWhiteSpace(selection.MacroTypeName) ? "SWE Macro" : selection.MacroTypeName,
                            CircuitIdentification = "CIR-" + index.ToString("000", CultureInfo.InvariantCulture),
                            CircuitDescription = string.IsNullOrWhiteSpace(selection.Description) ? "Selected from the SOLIDWORKS Electrical macro selector" : selection.Description,
                            LoadPower = 0,
                            PowerUnit = "kW",
                            PhaseMode = "tri",
                            PowerFactor = 0.92m,
                            Voltage = project.PowerVoltage,
                            BookMark = 1,
                            BookDescription = "Auto",
                            PageMark = 1,
                            PageTag = "01",
                            PageFileType = selection.FileType,
                            PageDescription = "Auto",
                            ImportStatus = "Pending",
                            MacroVariables = new List<MacroVariableAssignment>()
                        };

                        ApplyAutomaticPositionIfNeeded(existing, circuit, new CircuitDto());
                        store.AddCircuit(circuit);
                        existing.Add(circuit);
                    }
                }

                store.Save();
            }

            return GetState();
        }

        private object SelectMacroFromSwe()
        {
            MacroSelection selection = SelectMacroFromSweDialog();
            if (selection == null || selection.MacroIds.Count == 0)
            {
                return new { canceled = true };
            }

            int macroId = selection.MacroIds.First();
            return new
            {
                success = true,
                macroId = macroId,
                macroName = string.IsNullOrWhiteSpace(selection.DisplayName)
                    ? "Macro ID " + macroId.ToString(CultureInfo.InvariantCulture)
                    : selection.DisplayName,
                macroDescription = selection.Description,
                macroFileType = selection.FileType,
                macroTypeName = selection.MacroTypeName
            };
        }

        private object GetProjectPages()
        {
            List<ProjectPageInfo> pages = GetProjectPageInfos();

            return new
            {
                fileTypes = GetFileTypeOptions(),
                pages = pages.Select(p => new
                {
                    mark = p.Mark,
                    tag = p.Tag,
                    fileId = p.FileId,
                    pageFileId = p.FileId,
                    description = p.Description,
                    fileType = p.FileType,
                    fileTypeName = GetFileTypeName(p.FileType),
                    label = string.IsNullOrWhiteSpace(p.Description)
                        ? p.Tag
                        : p.Description + " (" + p.Tag + ")"
                }).ToList()
            };
        }

        private object GetUserConfigurations()
        {
            UserConfigurationsStore store = new UserConfigurationsStore();
            UserConfigurations configurations = store.Load();
            return new
            {
                configurations = configurations,
                validation = store.Validate(configurations)
            };
        }

        private object SaveUserConfigurations(object payload)
        {
            UserConfigurations configurations = ConvertPayload<UserConfigurations>(payload);
            UserConfigurationsStore store = new UserConfigurationsStore();
            store.Save(configurations);
            return new
            {
                configurations = store.Load(),
                validation = store.Validate(configurations)
            };
        }

        private object ValidateUserConfigurations(object payload)
        {
            UserConfigurations configurations = payload == null
                ? new UserConfigurationsStore().Load()
                : ConvertPayload<UserConfigurations>(payload);
            UserConfigurationsStore store = new UserConfigurationsStore();
            return store.Validate(configurations);
        }

        private object GeneratePageLayoutPreview(object payload)
        {
            PageLayoutPreviewRequest request = ConvertPayload<PageLayoutPreviewRequest>(payload);
            return new PageLayoutPreviewService().Generate(request);
        }

        private object DiagnoseBusWireAlignment(object payload)
        {
            BusWireAlignmentRequest request = ConvertPayload<BusWireAlignmentRequest>(payload);
            if (request.ProjectId <= 0)
            {
                request.ProjectId = SafeGetProjectId(TryGetCurrentProject());
            }
            if (request.PageMark <= 0)
            {
                request.PageMark = request.PageId;
            }

            return new BusWireAlignmentDiagnosticService(application).Diagnose(request);
        }

        private object DiagnoseMotorStarterFeederPattern(object payload)
        {
            MotorStarterFeederPatternRequest request = ConvertPayload<MotorStarterFeederPatternRequest>(payload);
            if (request.ProjectId <= 0)
            {
                request.ProjectId = SafeGetProjectId(TryGetCurrentProject());
            }
            if (request.PageMark <= 0)
            {
                request.PageMark = request.PageId;
            }

            return new MotorStarterFeederPatternDiagnosticService(application).Diagnose(request);
        }

        private object DiagnoseSqlBusPlacement(object payload)
        {
            CircuitDto dto = ConvertPayload<CircuitDto>(payload);
            if (dto.ProjectId <= 0)
            {
                dto.ProjectId = SafeGetProjectId(TryGetCurrentProject());
            }
            ResolvePageSelection(dto);
            ProjectRstSqlBusAuditRequest request = new ProjectRstSqlBusAuditRequest
            {
                ProjectId = dto.ProjectId,
                PageFileId = dto.PageFileId,
                PageMark = dto.PageMark,
                PageFileType = dto.PageFileType,
                PageDwgPath = Safe(dto.PageDwgPath),
                PageName = Safe(dto.PageDescription),
                PageTag = Safe(dto.PageTag),
                TargetPhases = new List<string> { "R", "S", "T" }
            };

            ProjectRstSqlBusAuditResult audit = new ProjectRstSqlBusReader(application).Audit(request);
            MacroGeometryResult geometryResult = null;
            try
            {
                geometryResult = new MacroGeometryService().GetGeometryByMacroId(dto.MacroId, dto.MacroName);
            }
            catch
            {
                geometryResult = null;
            }

            SqlBusAlignmentResult result = SqlBusPlacementCalculator.Calculate(audit, geometryResult, dto.SqlPlacementOffsetX, dto.SqlPlacementOffsetY, dto.MacroId, dto.MacroName, dto.Quantity, dto.SqlQuantityOverflowMode, dto.SqlQuantityOverflowTargetPageMark, dto.SqlQuantityOverflowTargetPageTag, dto.SqlQuantityOverflowTargetPageDescription);
            ApplyPageAwareSqlQuantitySplit(result, dto, request);
            LogSqlBusPlacement(result, false);
            return result;
        }

        private object CalibrateSqlBusMacroAnchors(object payload)
        {
            SqlBusMacroAnchorCalibrationRequest request = ConvertPayload<SqlBusMacroAnchorCalibrationRequest>(payload);
            EnrichCalibrationRequestFromCircuit(request);
            if (request.ProjectId <= 0)
            {
                request.ProjectId = SafeGetProjectId(TryGetCurrentProject());
            }

            ProjectRstSqlBusAuditRequest auditRequest = new ProjectRstSqlBusAuditRequest
            {
                ProjectId = request.ProjectId,
                PageFileId = request.PageFileId,
                PageMark = request.PageMark,
                PageFileType = request.PageFileType,
                PageDwgPath = Safe(request.PageDwgPath),
                PageName = Safe(request.PageName),
                PageTag = Safe(request.PageTag),
                TargetPhases = new List<string> { "R", "S", "T" }
            };

            ProjectRstSqlBusReader reader = new ProjectRstSqlBusReader(application);
            ProjectRstSqlBusAuditResult audit = reader.Audit(auditRequest);
            if (request.PageFileId <= 0 && audit != null && audit.PageFileId > 0)
            {
                request.PageFileId = audit.PageFileId;
            }
            SqlBusMacroAnchorCalibrationService service = new SqlBusMacroAnchorCalibrationService();
            SqlBusMacroAnchorCalibrationResult result = service.Calibrate(request, audit);
            if (!HasCompleteMeasuredAnchors(result))
            {
                string fallbackWarning;
                List<ProjectRstSqlLineSegment> fallbackSegments = reader.ReadNearMacroVerticalSegments(request, out fallbackWarning);
                if (!string.IsNullOrWhiteSpace(fallbackWarning))
                {
                    result.Warnings.Add(fallbackWarning);
                }

                if (fallbackSegments.Count > 0)
                {
                    ProjectRstSqlBusAuditResult fallbackAudit = audit ?? new ProjectRstSqlBusAuditResult();
                    fallbackAudit.Success = true;
                    fallbackAudit.ProjectId = request.ProjectId;
                    fallbackAudit.PageFileId = request.PageFileId > 0 ? request.PageFileId : fallbackAudit.PageFileId;
                    fallbackAudit.PageMark = request.PageMark;
                    fallbackAudit.Segments = fallbackSegments;
                    fallbackAudit.Phases = new List<ProjectRstSqlPhaseSummary>();
                    result = service.Calibrate(request, fallbackAudit);
                    if (!string.IsNullOrWhiteSpace(fallbackWarning))
                    {
                        result.Warnings.Add(fallbackWarning);
                    }
                }
            }
            service.WriteLog(request, result);
            return result;
        }

        private static bool HasCompleteMeasuredAnchors(SqlBusMacroAnchorCalibrationResult result)
        {
            return result != null
                && result.MeasuredAnchors != null
                && result.MeasuredAnchors.R != null && result.MeasuredAnchors.R.Found
                && result.MeasuredAnchors.S != null && result.MeasuredAnchors.S.Found
                && result.MeasuredAnchors.T != null && result.MeasuredAnchors.T.Found;
        }

        private void EnrichCalibrationRequestFromCircuit(SqlBusMacroAnchorCalibrationRequest request)
        {
            if (request == null || string.IsNullOrWhiteSpace(request.CircuitId))
            {
                return;
            }

            Guid circuitId;
            if (!Guid.TryParse(request.CircuitId, out circuitId))
            {
                return;
            }

            try
            {
                using (ExcelConfigurationStore store = new ExcelConfigurationStore(excelFilePath))
                {
                    CircuitConfiguration circuit = store.ListCircuits().FirstOrDefault(c => c.Id == circuitId);
                    if (circuit == null)
                    {
                        return;
                    }

                    if (request.MacroId <= 0) request.MacroId = circuit.MacroId;
                    if (string.IsNullOrWhiteSpace(request.MacroName)) request.MacroName = circuit.MacroName;
                    if (request.PositionX == 0) request.PositionX = circuit.PositionX;
                    if (request.PositionY == 0) request.PositionY = circuit.PositionY;
                    if (request.PageMark <= 0) request.PageMark = circuit.PageMark;
                    if (string.IsNullOrWhiteSpace(request.PageTag)) request.PageTag = circuit.PageTag;
                    if (request.PageFileType <= 0) request.PageFileType = circuit.PageFileType;
                    if (request.MacroWidth <= 0) request.MacroWidth = circuit.MacroWidth;
                    if (request.MacroHeight <= 0) request.MacroHeight = circuit.MacroHeight;
                }
            }
            catch
            {
            }
        }

        private object ResolvePageDrawingPath(object payload)
        {
            BusWireAlignmentRequest request = ConvertPayload<BusWireAlignmentRequest>(payload);
            return new PageDrawingPathResolver(application).Resolve(request);
        }

        private object DiscoverPageDrawingApi()
        {
            return new PageDrawingPathResolver(application).DiscoverApi();
        }

        private object AnalyzeMacroGeometry(object payload)
        {
            MacroGeometryDto dto = ConvertPayload<MacroGeometryDto>(payload);
            MacroGeometryResult geometryResult = new MacroGeometryService().GetGeometryByMacroId(dto.MacroId, dto.MacroName);

            SingleMacroPlacementPlan placement = null;
            PlacementPlan replicationPlan = null;
            SingleMacroUsableArea area = ResolveSingleMacroUsableArea(geometryResult);
            if (geometryResult.Success)
            {
                placement = CalculateSingleMacroPlacement(geometryResult, area, 1);
                int quantity = dto.Quantity <= 0 ? 1 : dto.Quantity;
                if (quantity > 1)
                {
                    replicationPlan = new SmartPlacementEngine().Plan(
                        ToMacroGeometryInput(geometryResult),
                        ToDomainUsableArea(area),
                        quantity);
                }
            }

            return new
            {
                success = geometryResult.Success,
                macroId = dto.MacroId,
                geometry = geometryResult.Geometry,
                macroHash = geometryResult.MacroHash,
                boundingBox = geometryResult.BoundingBox,
                insertionBase = geometryResult.InsertionBase,
                offsetFromInsertion = geometryResult.OffsetFromInsertion,
                pageLimits = geometryResult.PageLimits,
                fromCache = geometryResult.FromCache,
                source = geometryResult.Source,
                logs = geometryResult.Logs,
                replicationPlan = replicationPlan,
                message = geometryResult.Message,
                warnings = geometryResult.Warnings,
                pageLayout = new
                {
                    usableWidth = area.Width,
                    usableHeight = area.Height,
                    source = area.Source,
                    minX = area.MinX,
                    minY = area.MinY,
                    maxX = area.MaxX,
                    maxY = area.MaxY,
                    widthRatio = placement == null ? 0 : placement.WidthRatio,
                    heightRatio = placement == null ? 0 : placement.HeightRatio
                },
                placementHint = placement == null ? null : new
                {
                    strategy = placement.Strategy,
                    layoutCategory = placement.LayoutCategory,
                    positionX = placement.InsertX,
                    positionY = placement.InsertY,
                    pageMark = placement.PageMark,
                    usableArea = placement.UsableArea,
                    predictedBoundingBox = placement.PredictedBoundingBox,
                    geometrySource = placement.GeometrySource,
                    insertionBase = geometryResult.InsertionBase,
                    offsetFromInsertion = geometryResult.OffsetFromInsertion,
                    fromCache = geometryResult.FromCache,
                    warnings = placement.Warnings,
                    message = placement.Message
                }
            };
        }

        private object AnalyzeMacroVariables(object payload)
        {
            MacroGeometryDto dto = ConvertPayload<MacroGeometryDto>(payload);
            MacroVariableAnalysisResult result = new MacroVariableAnalyzer().Analyze(dto.MacroId, dto.MacroName);
            List<MacroComponentSlot> slots = new MacroComponentSlotBuilder().Build(result.Variables);
            EnrichComponentSlotNamesFromMacroDatabase(dto.MacroId, slots);
            return new
            {
                success = result.Success,
                structuredEwgAnalysisAvailable = result.StructuredEwgAnalysisAvailable,
                macroFile = result.MacroFile,
                drawingFile = result.DrawingFile,
                variables = result.Variables,
                componentSlots = slots,
                warnings = result.Warnings,
                logs = result.Logs
            };
        }

        private object DiagnoseMacro(object payload)
        {
            MacroGeometryDto dto = ConvertPayload<MacroGeometryDto>(payload);
            if (dto.MacroId <= 0)
            {
                return new
                {
                    success = false,
                    warnings = new[] { "MacroId was not provided." }
                };
            }

            return new MacroDiagnosticService().Diagnose(dto.MacroId);
        }

        private object AuditRstDetection(object payload)
        {
            RstDetectionAuditRequest dto = ConvertPayload<RstDetectionAuditRequest>(payload);
            return new RstDetectionAuditService().Audit(dto);
        }

        private object AuditProjectRstSqlBus(object payload)
        {
            ProjectRstSqlBusAuditRequest dto = ConvertPayload<ProjectRstSqlBusAuditRequest>(payload);
            if (dto.ProjectId <= 0)
            {
                dto.ProjectId = SafeGetProjectId(TryGetCurrentProject());
            }

            return new ProjectRstSqlBusReader(application).Audit(dto);
        }

        private object DiagnoseSymbolPreview(object payload)
        {
            string rawPayload = SerializePayloadForLog(payload);
            string symbolCode = ExtractSymbolCode(payload);
            LogSymbolPreviewRuntime("diagnoseSymbolPreview", rawPayload, symbolCode, null);
            if (string.IsNullOrWhiteSpace(symbolCode))
            {
                SymbolPreviewDiagnosticResult result = new SymbolPreviewDiagnosticResult
                {
                    Success = false,
                    ErrorMessage = "Missing technicalCode for symbol preview.",
                    SymbolCode = string.Empty
                };
                result.Warnings.Add("Missing technicalCode for symbol preview.");
                return result;
            }

            SymbolPreviewDiagnosticResult diagnostic = new SymbolPreviewDiagnosticService().DiagnoseSymbolPreview(symbolCode);
            LogSymbolPreviewRuntime("diagnoseSymbolPreview", rawPayload, symbolCode, diagnostic);
            return diagnostic;
        }

        private object GenerateSymbolPreview(object payload)
        {
            string rawPayload = SerializePayloadForLog(payload);
            string symbolCode = ExtractSymbolCode(payload);
            LogSymbolPreviewRuntime("generateSymbolPreview", rawPayload, symbolCode, null);
            if (string.IsNullOrWhiteSpace(symbolCode))
            {
                SymbolPreviewResult result = new SymbolPreviewResult
                {
                    Success = false,
                    ErrorMessage = "Missing technicalCode for symbol preview.",
                    SymbolCode = string.Empty
                };
                result.Warnings.Add("Missing technicalCode for symbol preview.");
                return result;
            }

            SymbolPreviewResult preview = new DxfToSvgSymbolPreviewService().GenerateSymbolPreview(symbolCode);
            LogSymbolPreviewRuntime("generateSymbolPreview", rawPayload, symbolCode, preview);
            return preview;
        }

        private object BuildMacroComponentSlots(object payload)
        {
            MacroVariablesDto dto = ConvertPayload<MacroVariablesDto>(payload);
            List<MacroComponentSlot> slots = new MacroComponentSlotBuilder().Build(dto.MacroVariables);
            return new
            {
                success = true,
                slots = slots
            };
        }


        private class ComponentNameInfo
        {
            public string Tag { get; set; }
            public string SymbolName { get; set; }
            public string SymbolDescription { get; set; }
            public SymbolDisplayInfo SymbolDisplayInfo { get; set; }
            public string ResolvedDwgPath { get; set; }
            public bool DwgExists { get; set; }

            public ComponentNameInfo()
            {
                Tag = string.Empty;
                SymbolName = string.Empty;
                SymbolDescription = string.Empty;
                ResolvedDwgPath = string.Empty;
            }
        }

        private void EnrichComponentSlotNamesFromMacroDatabase(int macroId, List<MacroComponentSlot> slots)
        {
            if (macroId <= 0 || slots == null || slots.Count == 0)
            {
                return;
            }

            try
            {
                UserConfigurationsStore configurationStore = new UserConfigurationsStore();
                UserConfigurations configurations = configurationStore.Load();
                if (configurations == null || string.IsNullOrWhiteSpace(configurations.ApplicationDataFolder))
                {
                    return;
                }

                MacroFolderResolveResult resolved = new MacroFolderResolver(configurationStore).Resolve(configurations.ApplicationDataFolder, macroId);
                if (!resolved.Success || string.IsNullOrWhiteSpace(resolved.DatabasePath) || !File.Exists(resolved.DatabasePath))
                {
                    return;
                }

                List<ComponentNameInfo> names = LoadComponentNamesFromMacroDatabase(resolved.DatabasePath, configurations.ApplicationDataFolder);
                if (names.Count == 0)
                {
                    return;
                }

                EnrichSymbolDisplayInfo(names, configurations.ApplicationDataFolder);

                List<MacroComponentSlot> orderedSlots = slots.OrderBy(slot => slot.SlotIndex).ToList();
                for (int i = 0; i < orderedSlots.Count; i++)
                {
                    MacroComponentSlot slot = orderedSlots[i];
                    int groupIndex = Math.Max(0, (slot.SlotIndex - 1) / 2);
                    if (groupIndex >= names.Count)
                    {
                        groupIndex = Math.Min(i, names.Count - 1);
                    }

                    ComponentNameInfo info = names[groupIndex];
                    ApplyComponentName(slot, info);
                }
            }
            catch
            {
                // UI fallback remains Component N when SQLite correlation is unavailable.
            }
        }

        private static List<ComponentNameInfo> LoadComponentNamesFromMacroDatabase(string databasePath, string applicationDataFolder)
        {
            List<ComponentNameInfo> result = new List<ComponentNameInfo>();
            HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            Dictionary<string, string> symbolDescriptions = LoadSymbolDescriptionsFromLibrary(applicationDataFolder);

            using (SQLiteConnection connection = new SQLiteConnection("Data Source=" + databasePath + ";Read Only=True;"))
            {
                connection.Open();
                using (SQLiteCommand command = connection.CreateCommand())
                {
                    command.CommandText = @"
SELECT
  COALESCE(NULLIF(c.com_tag, ''), NULLIF(c.com_tagroot, '')) AS component_tag,
  COALESCE(NULLIF(s.sym_blockname, ''), NULLIF(s.sym_macroname, '')) AS symbol_name,
  s.sym_id
FROM tew_symbol s
LEFT JOIN tew_component c ON c.com_id = s.sym_com_id
WHERE COALESCE(NULLIF(s.sym_blockname, ''), NULLIF(s.sym_macroname, ''), NULLIF(c.com_tag, ''), NULLIF(c.com_tagroot, '')) IS NOT NULL
ORDER BY s.sym_id;";

                    using (SQLiteDataReader reader = command.ExecuteReader())
                    {
                        while (reader.Read())
                        {
                            string tag = ReadString(reader, "component_tag");
                            string symbol = ReadString(reader, "symbol_name");
                            string key = (tag + "|" + symbol).Trim('|');
                            if (string.IsNullOrWhiteSpace(key) || seen.Contains(key))
                            {
                                continue;
                            }

                            seen.Add(key);
                            string cleanSymbol = CleanComponentNamePart(symbol);
                            string description;
                            symbolDescriptions.TryGetValue(cleanSymbol, out description);

                            result.Add(new ComponentNameInfo
                            {
                                Tag = CleanComponentNamePart(tag),
                                SymbolName = cleanSymbol,
                                SymbolDescription = CleanComponentNamePart(description)
                            });
                        }
                    }
                }
            }

            return result;
        }

        private void EnrichSymbolDisplayInfo(List<ComponentNameInfo> names, string applicationDataFolder)
        {
            Dictionary<string, SymbolDisplayInfo> cache = new Dictionary<string, SymbolDisplayInfo>(StringComparer.OrdinalIgnoreCase);
            SweSymbolMetadataService metadataService = new SweSymbolMetadataService(application);

            foreach (ComponentNameInfo info in names ?? new List<ComponentNameInfo>())
            {
                string symbolCode = CleanComponentNamePart(info == null ? string.Empty : info.SymbolName);
                if (string.IsNullOrWhiteSpace(symbolCode))
                {
                    continue;
                }

                SymbolDisplayInfo displayInfo;
                if (!cache.TryGetValue(symbolCode, out displayInfo))
                {
                    displayInfo = metadataService.GetSymbolDisplayInfo(symbolCode);
                    cache[symbolCode] = displayInfo;
                }

                info.SymbolDisplayInfo = displayInfo;
                info.ResolvedDwgPath = ResolveSymbolDwgPath(applicationDataFolder, symbolCode);
                info.DwgExists = !string.IsNullOrWhiteSpace(info.ResolvedDwgPath) && File.Exists(info.ResolvedDwgPath);
                LogSymbolPreviewFallback(symbolCode, info.ResolvedDwgPath, info.DwgExists);
            }
        }

        private static void ApplyComponentName(MacroComponentSlot slot, ComponentNameInfo info)
        {
            if (slot == null || info == null)
            {
                return;
            }

            // The component tag inside the macro may be temporary and can be generated only
            // after the macro is inserted in the project. Do not use it as the visible name here.
            string symbol = CleanComponentNamePart(info.SymbolName);
            string description = CleanComponentNamePart(info.SymbolDescription);
            SymbolDisplayInfo displayInfo = info.SymbolDisplayInfo;
            if (displayInfo != null && displayInfo.Success && !string.IsNullOrWhiteSpace(displayInfo.DisplayTitle))
            {
                slot.TechnicalCode = string.IsNullOrWhiteSpace(displayInfo.TechnicalCode) ? symbol : displayInfo.TechnicalCode;
                slot.ComponentName = displayInfo.TranslatedTitle;
                slot.DisplayName = displayInfo.DisplayTitle;
                slot.PreviewFailureReason = BuildPreviewFallbackReason(info);
                return;
            }

            if (!string.IsNullOrWhiteSpace(description))
            {
                slot.TechnicalCode = symbol;
                slot.ComponentName = description;
                slot.DisplayName = description;
                slot.PreviewFailureReason = BuildPreviewFallbackReason(info);
                return;
            }

            if (!string.IsNullOrWhiteSpace(symbol))
            {
                slot.TechnicalCode = symbol;
                slot.ComponentName = symbol;
                slot.DisplayName = symbol;
                slot.PreviewFailureReason = BuildPreviewFallbackReason(info);
            }
        }

        private static string ResolveSymbolDwgPath(string applicationDataFolder, string symbolCode)
        {
            if (string.IsNullOrWhiteSpace(applicationDataFolder) || string.IsNullOrWhiteSpace(symbolCode))
            {
                return string.Empty;
            }

            return Path.Combine(applicationDataFolder, "Block", symbolCode + ".dwg");
        }

        private static string BuildPreviewFallbackReason(ComponentNameInfo info)
        {
            string path = info == null ? string.Empty : info.ResolvedDwgPath;
            string exists = info != null && info.DwgExists ? "true" : "false";
            return "Preview generation not implemented. resolvedDwgPath=" + path + "; dwgExists=" + exists;
        }

        private static void LogSymbolPreviewFallback(string symbolCode, string resolvedDwgPath, bool dwgExists)
        {
            try
            {
                string folder = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "SKA",
                    "Automation_API");
                Directory.CreateDirectory(folder);
                string path = Path.Combine(folder, "symbol-preview-debug.log");
                string text =
                    "---- " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture) + " ----" + Environment.NewLine +
                    "symbolCode=" + (symbolCode ?? string.Empty) + Environment.NewLine +
                    "resolvedDwgPath=" + (resolvedDwgPath ?? string.Empty) + Environment.NewLine +
                    "dwgExists=" + dwgExists.ToString(CultureInfo.InvariantCulture) + Environment.NewLine +
                    "reason=Preview generation not implemented" + Environment.NewLine;
                File.AppendAllText(path, text);
            }
            catch
            {
            }
        }

        private static Dictionary<string, string> LoadSymbolDescriptionsFromLibrary(string applicationDataFolder)
        {
            Dictionary<string, string> result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

            try
            {
                if (string.IsNullOrWhiteSpace(applicationDataFolder) || !Directory.Exists(applicationDataFolder))
                {
                    return result;
                }

                IEnumerable<string> candidates = Directory.EnumerateFiles(applicationDataFolder, "*.sqlite", SearchOption.AllDirectories)
                    .Where(path => path.IndexOf("macro", StringComparison.OrdinalIgnoreCase) < 0)
                    .Take(80)
                    .ToList();

                foreach (string databasePath in candidates)
                {
                    TryLoadSymbolDescriptionsFromDatabase(databasePath, result);
                }
            }
            catch
            {
            }

            return result;
        }

        private static void TryLoadSymbolDescriptionsFromDatabase(string databasePath, Dictionary<string, string> result)
        {
            if (string.IsNullOrWhiteSpace(databasePath) || result == null || !File.Exists(databasePath))
            {
                return;
            }

            try
            {
                using (SQLiteConnection connection = new SQLiteConnection("Data Source=" + databasePath + ";Read Only=True;"))
                {
                    connection.Open();
                    if (!TableExists(connection, "tew_symbol") || !TableExists(connection, "tew_translatedtext"))
                    {
                        return;
                    }

                    using (SQLiteCommand command = connection.CreateCommand())
                    {
                        command.CommandText = @"
SELECT
  s.sym_blockname AS symbol_name,
  COALESCE(NULLIF(pt.tra_0, ''), NULLIF(en.tra_0, ''), NULLIF(anytra.tra_0, '')) AS symbol_description
FROM tew_symbol s
LEFT JOIN tew_translatedtext pt
  ON pt.tra_objectid = s.sym_id AND LOWER(pt.tra_strobjectid) IN ('sym', 'symbol') AND LOWER(pt.tra_lan_strid) = 'pt'
LEFT JOIN tew_translatedtext en
  ON en.tra_objectid = s.sym_id AND LOWER(en.tra_strobjectid) IN ('sym', 'symbol') AND LOWER(en.tra_lan_strid) = 'en'
LEFT JOIN tew_translatedtext anytra
  ON anytra.tra_objectid = s.sym_id AND LOWER(anytra.tra_strobjectid) IN ('sym', 'symbol')
WHERE COALESCE(NULLIF(s.sym_blockname, ''), '') <> ''
  AND COALESCE(NULLIF(pt.tra_0, ''), NULLIF(en.tra_0, ''), NULLIF(anytra.tra_0, '')) IS NOT NULL;";

                        using (SQLiteDataReader reader = command.ExecuteReader())
                        {
                            while (reader.Read())
                            {
                                string symbolName = CleanComponentNamePart(ReadString(reader, "symbol_name"));
                                string description = CleanComponentNamePart(ReadString(reader, "symbol_description"));
                                if (!string.IsNullOrWhiteSpace(symbolName) && !string.IsNullOrWhiteSpace(description) && !result.ContainsKey(symbolName))
                                {
                                    result[symbolName] = description;
                                }
                            }
                        }
                    }
                }
            }
            catch
            {
            }
        }

        private static bool TableExists(SQLiteConnection connection, string tableName)
        {
            try
            {
                using (SQLiteCommand command = connection.CreateCommand())
                {
                    command.CommandText = "SELECT COUNT(*) FROM sqlite_master WHERE type IN ('table','view') AND name = @name;";
                    command.Parameters.AddWithValue("@name", tableName);
                    object value = command.ExecuteScalar();
                    return Convert.ToInt32(value, CultureInfo.InvariantCulture) > 0;
                }
            }
            catch
            {
                return false;
            }
        }

        private static string ReadString(SQLiteDataReader reader, string columnName)
        {
            try
            {
                int ordinal = reader.GetOrdinal(columnName);
                if (ordinal < 0 || reader.IsDBNull(ordinal))
                {
                    return string.Empty;
                }
                return Convert.ToString(reader.GetValue(ordinal), CultureInfo.InvariantCulture) ?? string.Empty;
            }
            catch
            {
                return string.Empty;
            }
        }

        private static string CleanComponentNamePart(string value)
        {
            string text = Convert.ToString(value, CultureInfo.InvariantCulture) ?? string.Empty;
            text = text.Trim();
            if (string.IsNullOrWhiteSpace(text))
            {
                return string.Empty;
            }

            if (text.StartsWith("%", StringComparison.Ordinal) && text.EndsWith("%", StringComparison.Ordinal))
            {
                return string.Empty;
            }

            return Regex.Replace(text, @"\s+", " ");
        }

        private object SearchManufacturerParts(object payload)
        {
            EnsureApplication();
            ManufacturerPartSearchRequest request = ConvertPayload<ManufacturerPartSearchRequest>(payload);
            ManufacturerPartSearchResult result = new ManufacturerPartCatalogService(application).Search(request);
            return new
            {
                success = result.Success,
                items = result.Items,
                warnings = result.Warnings,
                message = result.Message
            };
        }

        private object TestManufacturerCatalogConnection()
        {
            EnsureApplication();
            ManufacturerCatalogConnectionTestResult result = new ManufacturerPartCatalogService(application).TestConnection();
            return new
            {
                success = result.Success,
                host = result.Host,
                database = result.Database,
                userProvided = result.UserProvided,
                message = result.Message
            };
        }

        private object SearchManufacturerPartLibrary(object payload)
        {
            EnsureApplication();
            Automation_API.Domain.ManufacturerPartSearchRequest request = ConvertPayload<Automation_API.Domain.ManufacturerPartSearchRequest>(payload);
            return new ManufacturerPartLibrarySearchService(application).Search(request);
        }

        private object GetManufacturerPartLibraryFacets(object payload)
        {
            EnsureApplication();
            Automation_API.Domain.ManufacturerPartSearchRequest request = ConvertPayload<Automation_API.Domain.ManufacturerPartSearchRequest>(payload);
            return new ManufacturerPartLibrarySearchService(application).GetFacets(request);
        }

        private object ApplyManufacturerPartFromLibrary(object payload)
        {
            Automation_API.Domain.ManufacturerPartSearchResult item = ConvertPayload<Automation_API.Domain.ManufacturerPartSearchResult>(payload);
            Automation_API.Domain.ManufacturerPartSearchResult selected = new ManufacturerPartLibrarySearchService(application).Apply(item);
            return new
            {
                success = true,
                item = selected,
                message = string.IsNullOrWhiteSpace(selected.Reference)
                    ? "Manufacturer selected. No reference was provided."
                    : "Manufacturer part selected from EXA catalog."
            };
        }

        private object DiscoverManufacturerPartApi()
        {
            EnsureApplication();
            return new ManufacturerPartApiDiscoveryService(application).Discover();
        }

        private object TestManufacturerPartApiCall(object payload)
        {
            EnsureApplication();
            ManufacturerPartApiTestRequest request = ConvertPayload<ManufacturerPartApiTestRequest>(payload);
            return new ManufacturerPartApiDiscoveryService(application).TestCall(request);
        }

        private object OpenManufacturerPartLibrary()
        {
            EnsureApplication();

            try
            {
                EwErrorCode errorCode = EwErrorCode.EW_UNDEFINED_ERROR;
                IEwDialogManufacturerPartSelectorX selector = application.getEwDialogManufacturerPartSelector(out errorCode);
                if (errorCode != EwErrorCode.EW_NO_ERROR)
                {
                    return ManufacturerPartSelectorFailure(errorCode);
                }

                if (selector == null)
                {
                    return new
                    {
                        success = false,
                        message = "SWE part selector unavailable: selector object is null."
                    };
                }

                try
                {
                    selector.setAllowMultiSelection(false);
                    int projectId = SafeGetProjectId(TryGetCurrentProject());
                    if (projectId > 0)
                    {
                        selector.setEwProjectID(projectId);
                    }
                }
                catch
                {
                }

                object selected = selector.show(out errorCode);
                if (errorCode != EwErrorCode.EW_NO_ERROR)
                {
                    return ManufacturerPartSelectorFailure(errorCode);
                }

                IEwProjectManufacturerPartX part = FirstSelectedManufacturerPart(selected);
                if (part == null)
                {
                    return new
                    {
                        success = true,
                        canceled = true,
                        message = "SWE part selector closed without selection."
                    };
                }

                ManufacturerPartCandidate candidate = ToManufacturerPartCandidate(part);

                return new
                {
                    success = true,
                    canceled = false,
                    selectedPart = candidate,
                    message = string.IsNullOrWhiteSpace(candidate.Reference)
                        ? "SWE part selected, but no reference was returned."
                        : "SWE part selected."
                };
            }
            catch (Exception ex)
            {
                return new
                {
                    success = false,
                    message = "SWE part selector error: " + ex.Message
                };
            }
        }

        private static object ManufacturerPartSelectorFailure(EwErrorCode errorCode)
        {
            string message;
            switch (errorCode)
            {
                case EwErrorCode.EW_INVALID_OBJECT:
                    message = "SWE part selector error: invalid selector object.";
                    break;
                case EwErrorCode.EW_PROJECT_NOTOPENED:
                    message = "SWE part selector error: no project is open. Open a project in SWE before selecting a part.";
                    break;
                case EwErrorCode.EW_UNDEFINED_ERROR:
                    message = "SWE part selector error: undefined SWE API error.";
                    break;
                default:
                    message = "SWE part selector error: " + errorCode.ToString();
                    break;
            }

            return new
            {
                success = false,
                errorCode = errorCode.ToString(),
                message = message
            };
        }

        private static IEwProjectManufacturerPartX FirstSelectedManufacturerPart(object selected)
        {
            if (selected == null)
            {
                return null;
            }

            IEwProjectManufacturerPartX direct = selected as IEwProjectManufacturerPartX;
            if (direct != null)
            {
                return direct;
            }

            Array array = selected as Array;
            if (array == null)
            {
                return null;
            }

            foreach (object item in array)
            {
                IEwProjectManufacturerPartX part = item as IEwProjectManufacturerPartX;
                if (part != null)
                {
                    return part;
                }
            }

            return null;
        }

        private static ManufacturerPartCandidate ToManufacturerPartCandidate(IEwProjectManufacturerPartX part)
        {
            return new ManufacturerPartCandidate
            {
                Manufacturer = SafePartString(part, "manufacturer"),
                Reference = SafePartString(part, "reference"),
                Description = SafePartString(part, "description"),
                Classification = SafePartString(part, "classification"),
                ClassificationPath = SafePartString(part, "classification"),
                Category = SafePartString(part, "classification"),
                Source = "swe-library"
            };
        }

        private static string SafePartString(IEwProjectManufacturerPartX part, string field)
        {
            if (part == null)
            {
                return string.Empty;
            }

            try
            {
                EwErrorCode errorCode;
                switch (field)
                {
                    case "manufacturer":
                        string manufacturer = part.getManufacturer(out errorCode);
                        return errorCode == EwErrorCode.EW_NO_ERROR ? Safe(manufacturer) : string.Empty;
                    case "reference":
                        string reference = part.getReference(out errorCode);
                        return errorCode == EwErrorCode.EW_NO_ERROR ? Safe(reference) : string.Empty;
                    case "description":
                        string description = part.getDescription("pt", out errorCode);
                        if (errorCode == EwErrorCode.EW_NO_ERROR && !string.IsNullOrWhiteSpace(description))
                        {
                            return Safe(description);
                        }

                        description = part.getDescription("en", out errorCode);
                        return errorCode == EwErrorCode.EW_NO_ERROR ? Safe(description) : string.Empty;
                    case "classification":
                        int classificationId = part.getClassificationID();
                        return classificationId > 0 ? "Class ID " + classificationId.ToString(CultureInfo.InvariantCulture) : string.Empty;
                    default:
                        return string.Empty;
                }
            }
            catch
            {
                return string.Empty;
            }
        }

        private MacroSelection SelectMacroFromSweDialog()
        {
            EnsureApplication();

            EwErrorCode errorCode;
            IEwDialogMacroSelectorX selector = application.getEwDialogMacroSelector(out errorCode);
            EnsureNoError(errorCode, "Could not open the SOLIDWORKS Electrical macro selector.");
            if (selector == null)
            {
                throw new InvalidOperationException("SOLIDWORKS Electrical did not return the macro selector.");
            }

            errorCode = selector.setMultiSelect(false);
            EnsureNoError(errorCode, "Could not configure the SOLIDWORKS Electrical macro selector.");

            object selected = null;
            bool accepted = selector.show(out selected, out errorCode);
            EnsureNoError(errorCode, "The SOLIDWORKS Electrical macro selector returned an error.");
            if (!accepted)
            {
                return null;
            }

            List<int> macroIds = ExtractIntegerList(selected);
            if (macroIds.Count == 0)
            {
                throw new InvalidOperationException("The macro was selected, but the API did not return a numeric ID. Send the selector signature/return value from this SDK so we can map it correctly.");
            }

            string displayName = TryExtractText(selected,
                "getTitle",
                "getName",
                "getMacroName",
                "getDescription",
                "Title",
                "Name",
                "MacroName",
                "Description");

            string description = TryExtractText(selected,
                "getDescription",
                "getTranslatedDescription",
                "Description",
                "TranslatedDescription");

            int fileType = TryExtractFileType(selected);
            MacroSelection resolved = macroIds.Count == 1
                ? ResolveMacroDetailsFromApi(macroIds[0])
                : null;

            return new MacroSelection
            {
                MacroIds = macroIds,
                DisplayName = !string.IsNullOrWhiteSpace(resolved?.DisplayName)
                    ? resolved.DisplayName
                    : string.IsNullOrWhiteSpace(displayName)
                    ? (macroIds.Count == 1 ? "Macro ID " + macroIds[0].ToString(CultureInfo.InvariantCulture) : "Macros selecionadas")
                    : displayName,
                Description = !string.IsNullOrWhiteSpace(resolved?.Description) ? resolved.Description : description,
                FileType = resolved != null && resolved.FileType != 0 ? resolved.FileType : fileType,
                MacroTypeName = resolved != null && !string.IsNullOrWhiteSpace(resolved.MacroTypeName)
                    ? resolved.MacroTypeName
                    : GetFileTypeName(fileType)
            };
        }

        private MacroSelection ResolveMacroDetailsFromApi(int macroId)
        {
            try
            {
                EwErrorCode errorCode;
                IEwEnvironmentX environment = application.getEwEnvironment(out errorCode);
                if (environment == null || errorCode != EwErrorCode.EW_NO_ERROR)
                {
                    return null;
                }

                IEwProjectManagerX macroManager = environment.getEwMacroManager(out errorCode);
                if (macroManager == null || errorCode != EwErrorCode.EW_NO_ERROR)
                {
                    return null;
                }

                IEwProjectX macro = macroManager.findEwProjectByID(macroId, out errorCode);
                if (macro == null || errorCode != EwErrorCode.EW_NO_ERROR)
                {
                    return null;
                }

                string name = macro.getName(out errorCode);
                if (errorCode != EwErrorCode.EW_NO_ERROR)
                {
                    name = string.Empty;
                }

                string description = macro.getDescription("pt", out errorCode);
                if (errorCode != EwErrorCode.EW_NO_ERROR || string.IsNullOrWhiteSpace(description))
                {
                    description = macro.getDescription("en", out errorCode);
                }

                return new MacroSelection
                {
                    DisplayName = name,
                    Description = errorCode == EwErrorCode.EW_NO_ERROR ? description : string.Empty,
                    FileType = 0,
                    MacroTypeName = GetFileTypeName(0)
                };
            }
            catch
            {
                return null;
            }
        }

        private static string TryExtractText(object target, params string[] memberNames)
        {
            if (target == null)
            {
                return string.Empty;
            }

            foreach (string memberName in memberNames)
            {
                try
                {
                    object value = TryInvokeGetter(target, memberName);
                    string text = Convert.ToString(value, CultureInfo.InvariantCulture);
                    if (!string.IsNullOrWhiteSpace(text) && !int.TryParse(text, out _))
                    {
                        return text;
                    }
                }
                catch
                {
                }

                try
                {
                    System.Reflection.PropertyInfo property = target.GetType().GetProperty(memberName);
                    if (property == null)
                    {
                        continue;
                    }

                    object value = property.GetValue(target, null);
                    string text = Convert.ToString(value, CultureInfo.InvariantCulture);
                    if (!string.IsNullOrWhiteSpace(text) && !int.TryParse(text, out _))
                    {
                        return text;
                    }
                }
                catch
                {
                }
            }

            return string.Empty;
        }

        private static int TryExtractFileType(object target)
        {
            if (target == null)
            {
                return 0;
            }

            foreach (string memberName in new[] { "getFileType", "getMacroFilterType", "getType", "FileType", "MacroFilterType", "Type" })
            {
                try
                {
                    object value = TryInvokeGetter(target, memberName);
                    int parsed;
                    if (TryConvertFileType(value, out parsed))
                    {
                        return NormalizeFileType(parsed);
                    }
                }
                catch
                {
                }

                try
                {
                    System.Reflection.PropertyInfo property = target.GetType().GetProperty(memberName);
                    if (property == null)
                    {
                        continue;
                    }

                    int parsed;
                    if (TryConvertFileType(property.GetValue(target, null), out parsed))
                    {
                        return NormalizeFileType(parsed);
                    }
                }
                catch
                {
                }
            }

            return 0;
        }

        private static bool TryConvertFileType(object value, out int fileType)
        {
            fileType = 0;
            if (value == null)
            {
                return false;
            }

            if (value is int)
            {
                fileType = (int)value;
                return true;
            }

            string text = Convert.ToString(value, CultureInfo.InvariantCulture);
            if (int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out fileType))
            {
                return true;
            }

            if (text.IndexOf("line", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                fileType = 1;
                return true;
            }

            if (text.IndexOf("cover", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                fileType = 5;
                return true;
            }

            if (text.IndexOf("layout", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                fileType = 9;
                return true;
            }

            if (text.IndexOf("mixed", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                fileType = 12;
                return true;
            }

            if (text.IndexOf("schem", StringComparison.OrdinalIgnoreCase) >= 0 || text.IndexOf("folio", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                fileType = 0;
                return true;
            }

            return false;
        }

        private object InvokeApplicationMethodWithOutError(string methodName, string errorMessage)
        {
            System.Reflection.MethodInfo method = application.GetType().GetMethod(methodName);
            if (method == null)
            {
                string available = string.Join(", ", application.GetType().GetMethods()
                    .Select(m => m.Name)
                    .Where(n => n.IndexOf("Macro", StringComparison.OrdinalIgnoreCase) >= 0 || n.IndexOf("Dialog", StringComparison.OrdinalIgnoreCase) >= 0)
                    .Distinct()
                    .OrderBy(n => n));

                throw new MissingMethodException(errorMessage + " Method not found: " + methodName + ". Related methods available: " + available);
            }

            object[] args = new object[] { EwErrorCode.EW_UNDEFINED_ERROR };
            object result = method.Invoke(application, args);
            EwErrorCode errorCode = args.Length > 0 && args[0] is EwErrorCode ? (EwErrorCode)args[0] : EwErrorCode.EW_NO_ERROR;
            EnsureNoError(errorCode, errorMessage);
            return result;
        }

        private static void TryInvokeOptionalMethod(object target, string methodName, params object[] args)
        {
            System.Reflection.MethodInfo method = target.GetType().GetMethod(methodName);
            if (method == null)
            {
                return;
            }

            method.Invoke(target, args);
        }

        private bool TryShowMacroSelector(object selector, out object selected)
        {
            selected = null;
            System.Reflection.MethodInfo show = selector.GetType().GetMethod("show");
            if (show == null)
            {
                throw new MissingMethodException("The macro selector returned by the API does not expose a show() method. Send the selector signature from this SDK so we can map it correctly.");
            }

            object[] args;
            object result;
            System.Reflection.ParameterInfo[] parameters = show.GetParameters();

            if (parameters.Length == 2)
            {
                args = new object[] { null, EwErrorCode.EW_UNDEFINED_ERROR };
                result = show.Invoke(selector, args);
                selected = args[0];
                EwErrorCode errorCode = args[1] is EwErrorCode ? (EwErrorCode)args[1] : EwErrorCode.EW_NO_ERROR;
                EnsureNoError(errorCode, "The SOLIDWORKS Electrical macro selector returned an error.");
                return result is bool ? (bool)result : true;
            }

            if (parameters.Length == 1)
            {
                args = new object[] { EwErrorCode.EW_UNDEFINED_ERROR };
                result = show.Invoke(selector, args);
                EwErrorCode errorCode = args[0] is EwErrorCode ? (EwErrorCode)args[0] : EwErrorCode.EW_NO_ERROR;
                EnsureNoError(errorCode, "The SOLIDWORKS Electrical macro selector returned an error.");
                selected = TryInvokeGetter(selector, "getSelectedMacroID") ?? TryInvokeGetter(selector, "getSelectedMacroIDs") ?? TryInvokeGetter(selector, "getSelectedID");
                return true;
            }

            if (parameters.Length == 0)
            {
                result = show.Invoke(selector, new object[0]);
                selected = TryInvokeGetter(selector, "getSelectedMacroID") ?? TryInvokeGetter(selector, "getSelectedMacroIDs") ?? TryInvokeGetter(selector, "getSelectedID");
                if (result is bool) return (bool)result;
                if (result is EwErrorCode) EnsureNoError((EwErrorCode)result, "The SOLIDWORKS Electrical macro selector returned an error.");
                return true;
            }

            throw new InvalidOperationException("Unexpected show() signature on the macro selector. Send the selector signature from this SDK so we can map it correctly.");
        }

        private static object TryInvokeGetter(object target, string methodName)
        {
            System.Reflection.MethodInfo method = target.GetType().GetMethod(methodName);
            if (method == null)
            {
                return null;
            }

            return method.Invoke(target, new object[0]);
        }

        private static List<int> ExtractIntegerList(object value)
        {
            List<int> values = new List<int>();
            AppendIntegerValues(value, values);
            return values.Distinct().Where(v => v > 0).ToList();
        }

        private static void AppendIntegerValues(object value, List<int> values)
        {
            if (value == null)
            {
                return;
            }

            if (value is int)
            {
                values.Add((int)value);
                return;
            }

            if (value is short)
            {
                values.Add((short)value);
                return;
            }

            if (value is long)
            {
                long longValue = (long)value;
                if (longValue > 0 && longValue <= int.MaxValue)
                {
                    values.Add((int)longValue);
                }
                return;
            }

            Array array = value as Array;
            if (array != null)
            {
                foreach (object item in array)
                {
                    AppendIntegerValues(item, values);
                }
                return;
            }

            int parsed;
            if (int.TryParse(Convert.ToString(value, CultureInfo.InvariantCulture), NumberStyles.Integer, CultureInfo.InvariantCulture, out parsed))
            {
                values.Add(parsed);
            }
        }

        private object ImportToSwe()
        {
            if (application == null)
            {
                throw new InvalidOperationException("Could not connect to SOLIDWORKS Electrical.");
            }

            int pendingBeforeImport;
            using (ExcelConfigurationStore store = new ExcelConfigurationStore(excelFilePath))
            {
                pendingBeforeImport = store.ListCircuits().Count(c => ExcelConfigurationStore.IsPendingImportStatus(c.ImportStatus));
                if (pendingBeforeImport <= 0)
                {
                    throw new InvalidOperationException("There are no pending macros to import. Imported macros are kept in Circuit List and Page List, but they are not written to Excel Automation again.");
                }

                store.Save();
            }

            string logFile = Path.ChangeExtension(excelFilePath, ".log");
            SolidWorksElectricalAutomationService automationService = new SolidWorksElectricalAutomationService(application);
            EwErrorCode result = automationService.RunExcelAutomation(excelFilePath, logFile);
            bool success = result == EwErrorCode.EW_NO_ERROR;
            int markedImported = 0;

            if (success)
            {
                using (ExcelConfigurationStore store = new ExcelConfigurationStore(excelFilePath))
                {
                    markedImported = store.MarkPendingCircuitsAsImported();
                    store.Save();
                }
            }

            return new
            {
                result = result.ToString(),
                logFile = logFile,
                success = success,
                pendingBeforeImport = pendingBeforeImport,
                markedImported = markedImported,
                state = GetState()
            };
        }

        private object PreviewExcelAutomation()
        {
            EnsureStore();
            string debugFilePath = Path.Combine(Path.GetDirectoryName(excelFilePath), "debug-preview.xlsx");

            using (ExcelConfigurationStore store = new ExcelConfigurationStore(excelFilePath))
            {
                int pendingCount = store.ListCircuits().Count(c => ExcelConfigurationStore.IsPendingImportStatus(c.ImportStatus));
                ExcelAutomationPreview preview = store.BuildPreview();
                store.SaveDebugCopy(debugFilePath);

                return new
                {
                    excelFilePath = excelFilePath,
                    debugFilePath = debugFilePath,
                    sheet1 = preview.Sheet1Rows,
                    sheet2 = preview.Sheet2Rows,
                    placementDiagnostics = store.ListCircuits()
                        .Where(c => ExcelConfigurationStore.IsPendingImportStatus(c.ImportStatus))
                        .Select(c => new
                        {
                            circuitId = c.Id,
                            macroName = c.MacroName,
                            placementStrategy = c.PlacementStrategy,
                            placementSource = c.PlacementSource,
                            positionX = c.PositionX,
                            positionY = c.PositionY,
                            pageMark = c.PageMark,
                            sqlPlacementOffsetX = c.SqlPlacementOffsetX,
                            sqlPlacementOffsetY = c.SqlPlacementOffsetY,
                            sqlPlacementDiagnostic = c.SqlPlacementDiagnosticJson
                        })
                        .ToList(),
                    pendingCount = pendingCount
                };
            }
        }

        private void ResolvePageSelection(CircuitDto dto)
        {
            dto.PageFileType = NormalizeFileType(dto.PageFileType);

            if (string.Equals(dto.PageMode, "new", StringComparison.OrdinalIgnoreCase))
            {
                if (dto.PageMark <= 0)
                {
                    dto.PageMark = GetNextPageMark(dto.PageFileType);
                }

                if (string.IsNullOrWhiteSpace(dto.PageTag))
                {
                    dto.PageTag = FormatPageTag(dto.PageMark);
                }

                if (string.IsNullOrWhiteSpace(dto.PageDescription))
                {
                    throw new InvalidOperationException("Page description is required when inserting into a new page.");
                }

                dto.PageDescription = dto.PageDescription.Trim();

                return;
            }

            if (dto.PageMark <= 0)
            {
                throw new InvalidOperationException("Select a project page.");
            }

            if (string.IsNullOrWhiteSpace(dto.PageTag))
            {
                dto.PageTag = FormatPageTag(dto.PageMark);
            }

            if (string.IsNullOrWhiteSpace(dto.PageDescription))
            {
                ProjectPageInfo selected = GetProjectPageInfos()
                    .FirstOrDefault(p => p.Mark == dto.PageMark && p.FileType == dto.PageFileType);
                if (selected != null)
                {
                    dto.PageDescription = selected.Description;
                }
            }
        }

        private int GetNextPageMark(int fileType)
        {
            List<ProjectPageInfo> pages = GetProjectPageInfos();
            int last = pages
                .Where(p => p.FileType == fileType)
                .Select(p => p.Mark)
                .DefaultIfEmpty(0)
                .Max();

            return last + 1;
        }

        private string GetDefaultPageDescription(int fileType)
        {
            ProjectPageInfo lastSameType = GetProjectPageInfos()
                .Where(p => p.FileType == fileType && !string.IsNullOrWhiteSpace(p.Description))
                .OrderByDescending(p => p.Mark)
                .FirstOrDefault();

            if (lastSameType != null)
            {
                return lastSameType.Description;
            }

            switch (NormalizeFileType(fileType))
            {
                case 1:
                    return "Line Diagram";
                case 5:
                    return "Cover Page";
                case 9:
                    return "2D Layout";
                case 12:
                    return "Scheme mixed";
                default:
                    return "Esquema eletrico";
            }
        }

        private List<ProjectPageInfo> GetProjectPageInfos()
        {
            List<ProjectPageInfo> result = new List<ProjectPageInfo>();

            if (application == null)
            {
                return result;
            }

            IEwProjectX project = TryGetCurrentProject();
            if (project == null)
            {
                return result;
            }

            EwErrorCode errorCode;
            IEwProjectFileManagerX manager = project.getEwProjectFileManager(out errorCode);
            if (manager == null || errorCode != EwErrorCode.EW_NO_ERROR)
            {
                return result;
            }

            object files = manager.getEwProjectFileArray(out errorCode);
            if (files == null || errorCode != EwErrorCode.EW_NO_ERROR)
            {
                return result;
            }

            Array array = files as Array;
            if (array != null)
            {
                foreach (object item in array)
                {
                    AddProjectPageInfo(result, item as IEwProjectFileX);
                }
            }
            else
            {
                AddProjectPageInfo(result, files as IEwProjectFileX);
            }

            return result
                .Where(p => p.Mark > 0)
                .GroupBy(p => new { p.Mark, p.FileType })
                .Select(g => g.First())
                .OrderBy(p => p.FileType)
                .ThenBy(p => p.Mark)
                .ToList();
        }

        private static void AddProjectPageInfo(List<ProjectPageInfo> result, IEwProjectFileX file)
        {
            if (file == null)
            {
                return;
            }

            EwErrorCode errorCode;
            string tag = file.getTag(out errorCode);
            if (errorCode != EwErrorCode.EW_NO_ERROR || string.IsNullOrWhiteSpace(tag))
            {
                tag = string.Empty;
            }

            int mark = file.getTagNumber(out errorCode);
            if (errorCode != EwErrorCode.EW_NO_ERROR || mark <= 0)
            {
                int.TryParse(tag, NumberStyles.Integer, CultureInfo.InvariantCulture, out mark);
            }

            if (string.IsNullOrWhiteSpace(tag))
            {
                tag = FormatPageTag(mark);
            }

            int fileType = (int)file.getFileType();
            result.Add(new ProjectPageInfo
            {
                Mark = mark,
                Tag = tag.Trim(),
                FileId = SafeGetProjectFileId(file),
                FileType = NormalizeFileType(fileType),
                Description = SafeGetFileDescription(file)
            });
        }

        private static int SafeGetProjectFileId(IEwProjectFileX file)
        {
            if (file == null)
            {
                return 0;
            }

            foreach (string methodName in new[] { "getID", "getId", "getFileID", "getFileId", "getDatabaseID", "getDatabaseId" })
            {
                try
                {
                    MethodInfo method = file.GetType().GetMethod(methodName, Type.EmptyTypes);
                    if (method != null)
                    {
                        object value = method.Invoke(file, null);
                        int parsed;
                        if (TryParseInt(value, out parsed) && parsed > 0)
                        {
                            return parsed;
                        }
                    }

                    foreach (MethodInfo candidate in file.GetType().GetMethods().Where(m => string.Equals(m.Name, methodName, StringComparison.OrdinalIgnoreCase)))
                    {
                        ParameterInfo[] parameters = candidate.GetParameters();
                        if (parameters.Length == 1 && parameters[0].ParameterType.IsByRef)
                        {
                            object[] args = { EwErrorCode.EW_NO_ERROR };
                            object value = candidate.Invoke(file, args);
                            int parsed;
                            if (TryParseInt(value, out parsed) && parsed > 0)
                            {
                                return parsed;
                            }
                        }
                    }
                }
                catch
                {
                }
            }

            return 0;
        }

        private static bool TryParseInt(object value, out int result)
        {
            result = 0;
            if (value == null)
            {
                return false;
            }

            try
            {
                return int.TryParse(Convert.ToString(value, CultureInfo.InvariantCulture), NumberStyles.Integer, CultureInfo.InvariantCulture, out result);
            }
            catch
            {
                return false;
            }
        }

        private static string SafeGetFileDescription(IEwProjectFileX file)
        {
            foreach (string language in new[] { "pt", "en", "fr", string.Empty })
            {
                try
                {
                    EwErrorCode errorCode;
                    string description = file.getDescription(language, out errorCode);
                    if (errorCode == EwErrorCode.EW_NO_ERROR && !string.IsNullOrWhiteSpace(description))
                    {
                        return description;
                    }
                }
                catch
                {
                }
            }

            return string.Empty;
        }

        private static object[] GetFileTypeOptions()
        {
            return new object[]
            {
                new { value = 0, label = "Schematic" },
                new { value = 1, label = "Line Diagram" },
                new { value = 5, label = "Cover Page" },
                new { value = 9, label = "2D Layout" },
                new { value = 12, label = "Scheme mixed" }
            };
        }

        private static int NormalizeFileType(int fileType)
        {
            switch (fileType)
            {
                case 1:
                case 5:
                case 9:
                case 12:
                    return fileType;
                default:
                    return 0;
            }
        }

        private static string GetFileTypeName(int fileType)
        {
            switch (NormalizeFileType(fileType))
            {
                case 1:
                    return "Line Diagram";
                case 5:
                    return "Cover Page";
                case 9:
                    return "2D Layout";
                case 12:
                    return "Scheme mixed";
                default:
                    return "Schematic";
            }
        }

        private void EnsureStore()
        {
            AppPaths.EnsureExcelAutomationFile(application);
            using (ExcelConfigurationStore store = new ExcelConfigurationStore(excelFilePath))
            {
                store.Save();
            }
        }

        private IEwProjectManagerX GetProjectManager()
        {
            EnsureApplication();

            EwErrorCode errorCode;
            IEwEnvironmentX environment = application.getEwEnvironment(out errorCode);
            EnsureNoError(errorCode, "Could not access the SOLIDWORKS Electrical environment.");

            if (environment == null)
            {
                throw new InvalidOperationException("SOLIDWORKS Electrical did not return the environment instance.");
            }

            IEwProjectManagerX projectManager = environment.getEwProjectManager(out errorCode);
            EnsureNoError(errorCode, "Could not access the SOLIDWORKS Electrical project manager.");

            if (projectManager == null)
            {
                throw new InvalidOperationException("SOLIDWORKS Electrical did not return the project manager instance.");
            }

            return projectManager;
        }

        private bool TryGetSelectedProjectIdFromDialog(out int projectId, out string debugInfo)
        {
            projectId = 0;
            debugInfo = "dialog-null";

            if (projectManagerDialog == null)
            {
                return false;
            }

            try
            {
                EwErrorCode errorCode;
                object selected = projectManagerDialog.getSelectedProjectID(out errorCode);
                debugInfo = "selectedError=" + errorCode.ToString() + "; selected=" + DescribeVariant(selected);

                if (errorCode != EwErrorCode.EW_NO_ERROR)
                {
                    return false;
                }

                return TryExtractProjectId(selected, out projectId);
            }
            catch (Exception ex)
            {
                debugInfo = "selectedException=" + ex.Message;
                return false;
            }
        }

        private HashSet<int> GetProjectIdSnapshot()
        {
            HashSet<int> ids = new HashSet<int>();

            try
            {
                foreach (ProjectListItem item in GetProjectListItems())
                {
                    if (item.ProjectId > 0)
                    {
                        ids.Add(item.ProjectId);
                    }
                }
            }
            catch
            {
            }

            return ids;
        }

        private bool TryFindNewProjectCreatedAfterDialog(out int projectId, out string projectName)
        {
            projectId = 0;
            projectName = string.Empty;

            try
            {
                HashSet<int> before = projectIdsBeforeProjectManager ?? new HashSet<int>();
                List<ProjectListItem> after = GetProjectListItems();
                ProjectListItem created = after
                    .Where(p => p.ProjectId > 0 && !before.Contains(p.ProjectId))
                    .OrderByDescending(p => p.ProjectId)
                    .FirstOrDefault();

                if (created != null)
                {
                    projectId = created.ProjectId;
                    projectName = created.ProjectName;
                    return true;
                }
            }
            catch
            {
            }

            return false;
        }

        private List<ProjectListItem> GetProjectListItems()
        {
            List<ProjectListItem> result = new List<ProjectListItem>();
            IEwProjectManagerX projectManager = GetProjectManager();

            EwErrorCode errorCode;
            object projects = projectManager.getEwProjectArray(out errorCode);
            if (errorCode != EwErrorCode.EW_NO_ERROR || projects == null)
            {
                return result;
            }

            Array array = projects as Array;
            if (array != null)
            {
                foreach (object item in array)
                {
                    AddProjectListItem(result, item);
                }
            }
            else
            {
                AddProjectListItem(result, projects);
            }

            return result;
        }

        private void AddProjectListItem(List<ProjectListItem> result, object item)
        {
            if (item == null)
            {
                return;
            }

            IEwProjectX project = item as IEwProjectX;
            if (project != null)
            {
                int id = SafeGetProjectId(project);
                if (id > 0)
                {
                    result.Add(new ProjectListItem
                    {
                        ProjectId = id,
                        ProjectName = SafeGetProjectName(project)
                    });
                }
                return;
            }

            int projectId;
            if (!TryExtractProjectId(item, out projectId))
            {
                object reflectedId = TryInvokeAnyGetter(item, "getID", "getId", "getProjectID", "getProjectId");
                TryExtractProjectId(reflectedId, out projectId);
            }

            if (projectId > 0)
            {
                IEwProjectX found = TryFindProjectById(projectId);
                result.Add(new ProjectListItem
                {
                    ProjectId = projectId,
                    ProjectName = SafeGetProjectName(found, item)
                });
            }
        }

        private static string DescribeVariant(object value)
        {
            if (value == null)
            {
                return "null";
            }

            try
            {
                Array array = value as Array;
                if (array != null)
                {
                    List<string> parts = new List<string>();
                    foreach (object item in array)
                    {
                        parts.Add(item == null ? "null" : Convert.ToString(item, CultureInfo.InvariantCulture));
                    }
                    return "Array[" + string.Join(",", parts.ToArray()) + "]";
                }

                return value.GetType().FullName + ":" + Convert.ToString(value, CultureInfo.InvariantCulture);
            }
            catch
            {
                return value.GetType().FullName;
            }
        }

        private void EnsureApplication()
        {
            if (application == null)
            {
                throw new InvalidOperationException("Could not connect to SOLIDWORKS Electrical.");
            }
        }

        private static void EnsureNoError(EwErrorCode errorCode, string message)
        {
            if (errorCode != EwErrorCode.EW_NO_ERROR)
            {
                throw new InvalidOperationException(message + " Result: " + errorCode);
            }
        }

        private IEwProjectX TryGetCurrentProject()
        {
            try
            {
                EwErrorCode errorCode;
                IEwProjectX project = application.getEwProjectCurrent(out errorCode);
                return errorCode == EwErrorCode.EW_NO_ERROR ? project : null;
            }
            catch
            {
                return null;
            }
        }

        private IEwProjectX TryFindProjectById(int projectId)
        {
            if (projectId <= 0)
            {
                return null;
            }

            try
            {
                IEwProjectManagerX projectManager = GetProjectManager();
                EwErrorCode errorCode;
                IEwProjectX project = projectManager.findEwProjectByID(projectId, out errorCode);
                return errorCode == EwErrorCode.EW_NO_ERROR ? project : null;
            }
            catch
            {
                return null;
            }
        }

        private static int SafeGetProjectId(IEwProjectX project)
        {
            if (project == null)
            {
                return 0;
            }

            try
            {
                return project.getID();
            }
            catch
            {
                return 0;
            }
        }

        private static string SafeGetProjectName(IEwProjectX project)
        {
            return SafeGetProjectName(project, null);
        }

        private static string SafeGetProjectName(IEwProjectX project, object fallbackSource)
        {
            if (project == null)
            {
                object reflected = TryInvokeAnyGetter(fallbackSource, "getName", "getProjectName", "getDisplayName");
                return reflected == null ? string.Empty : Convert.ToString(reflected, CultureInfo.InvariantCulture);
            }

            try
            {
                EwErrorCode errorCode;
                string name = project.getName(out errorCode);
                return errorCode == EwErrorCode.EW_NO_ERROR ? name : string.Empty;
            }
            catch
            {
                object reflected = TryInvokeAnyGetter(fallbackSource, "getName", "getProjectName", "getDisplayName");
                return reflected == null ? string.Empty : Convert.ToString(reflected, CultureInfo.InvariantCulture);
            }
        }
        private ActiveProjectInfo FindBestActiveProjectInfo(string source)
        {
            // Official API path: IEwApplicationX.getEwProjectCurrent gets the active project.
            // Some SWE states return null here even when a project is visible in the tree,
            // so we also check the list of projects with IEwApplicationX.isEwProjectOpened.
            IEwProjectX current = TryGetCurrentProject();
            int currentId = SafeGetProjectId(current);
            if (current != null || currentId > 0)
            {
                return new ActiveProjectInfo
                {
                    ProjectObject = current,
                    ProjectId = currentId,
                    ProjectName = SafeGetProjectName(current),
                    Source = source + ":getEwProjectCurrent",
                    Debug = "Detected via IEwApplicationX.getEwProjectCurrent."
                };
            }

            ActiveProjectInfo opened = TryFindOpenedProjectFromProjectList(source + ":isEwProjectOpened");
            if (opened != null)
            {
                return opened;
            }

            ActiveProjectInfo fromDocument = TryGetProjectFromCurrentDocument(source + ":getEwDocumentCurrent");
            if (fromDocument != null)
            {
                return fromDocument;
            }

            return null;
        }

        private ActiveProjectInfo TryFindOpenedProjectFromProjectList(string source)
        {
            try
            {
                List<ProjectListItem> projects = GetProjectListItems();
                foreach (ProjectListItem item in projects.OrderByDescending(p => p.ProjectId))
                {
                    if (item.ProjectId <= 0)
                    {
                        continue;
                    }

                    EwErrorCode errorCode;
                    bool opened = application.isEwProjectOpened(item.ProjectId, out errorCode);
                    if (errorCode == EwErrorCode.EW_NO_ERROR && opened)
                    {
                        IEwProjectX found = TryFindProjectById(item.ProjectId);
                        return new ActiveProjectInfo
                        {
                            ProjectObject = found,
                            ProjectId = item.ProjectId,
                            ProjectName = string.IsNullOrWhiteSpace(item.ProjectName) ? SafeGetProjectName(found) : item.ProjectName,
                            Source = source,
                            Debug = "Detected by enumerating IEwProjectManagerX.getEwProjectArray and checking IEwApplicationX.isEwProjectOpened."
                        };
                    }
                }
            }
            catch (Exception ex)
            {
                return new ActiveProjectInfo
                {
                    ProjectId = 0,
                    ProjectName = string.Empty,
                    Source = source,
                    Debug = "Project list opened check failed: " + ex.Message
                };
            }

            return null;
        }

        private ActiveProjectInfo TryGetProjectFromCurrentDocument(string source)
        {
            try
            {
                EwErrorCode errorCode;
                object document = application.getEwDocumentCurrent(out errorCode);
                if (errorCode != EwErrorCode.EW_NO_ERROR || document == null)
                {
                    return null;
                }

                object projectObject = TryInvokeAnyGetter(document,
                    "getEwProjectX",
                    "getEwProject",
                    "getProject",
                    "getParentProject");

                IEwProjectX project = projectObject as IEwProjectX;
                int projectId = SafeGetProjectId(project);

                if (project == null)
                {
                    TryExtractProjectId(projectObject, out projectId);
                    project = TryFindProjectById(projectId);
                }

                if (project != null || projectId > 0)
                {
                    return new ActiveProjectInfo
                    {
                        ProjectObject = project,
                        ProjectId = projectId,
                        ProjectName = SafeGetProjectName(project),
                        Source = source,
                        Debug = "Detected through IEwApplicationX.getEwDocumentCurrent and document project getter."
                    };
                }
            }
            catch
            {
            }

            return null;
        }

        private static object TryInvokeAnyGetter(object target, params string[] names)
        {
            if (target == null)
            {
                return null;
            }

            Type type = target.GetType();
            foreach (string name in names)
            {
                try
                {
                    System.Reflection.MethodInfo method = type.GetMethod(name);
                    if (method == null)
                    {
                        continue;
                    }

                    System.Reflection.ParameterInfo[] parameters = method.GetParameters();
                    if (parameters.Length == 0)
                    {
                        return method.Invoke(target, new object[0]);
                    }

                    if (parameters.Length == 1 && parameters[0].ParameterType.IsByRef)
                    {
                        object[] args = new object[] { EwErrorCode.EW_UNDEFINED_ERROR };
                        object result = method.Invoke(target, args);
                        if (args[0] is EwErrorCode && (EwErrorCode)args[0] != EwErrorCode.EW_NO_ERROR)
                        {
                            continue;
                        }

                        return result;
                    }
                }
                catch
                {
                }
            }

            return null;
        }


        private static bool TryExtractProjectId(object value, out int projectId)
        {
            projectId = 0;
            if (value == null)
            {
                return false;
            }

            if (value is int)
            {
                projectId = (int)value;
                return projectId > 0;
            }

            if (value is short)
            {
                projectId = (short)value;
                return projectId > 0;
            }

            if (value is long)
            {
                long longValue = (long)value;
                if (longValue > 0 && longValue <= int.MaxValue)
                {
                    projectId = (int)longValue;
                    return true;
                }
            }

            Array array = value as Array;
            if (array != null)
            {
                foreach (object item in array)
                {
                    if (TryExtractProjectId(item, out projectId))
                    {
                        return true;
                    }
                }
            }

            return int.TryParse(Convert.ToString(value, CultureInfo.InvariantCulture), NumberStyles.Integer, CultureInfo.InvariantCulture, out projectId) && projectId > 0;
        }


        private object GetCurrentSweProjectInfo()
        {
            try
            {
                ActiveProjectInfo info = FindBestActiveProjectInfo("get-state");
                if (info == null || (info.ProjectId <= 0 && info.ProjectObject == null))
                {
                    return new { opened = false };
                }

                return new
                {
                    opened = true,
                    id = info.ProjectId,
                    name = string.IsNullOrWhiteSpace(info.ProjectName) ? "Active project" : info.ProjectName,
                    source = info.Source,
                    debug = info.Debug
                };
            }
            catch (Exception ex)
            {
                return new { opened = false, error = ex.Message };
            }
        }

        private object BuildPageSummary(List<CircuitConfiguration> circuits)
        {
            return circuits
                .GroupBy(c => new
                {
                    Book = string.IsNullOrWhiteSpace(c.BookDescription) ? "Auto" : c.BookDescription,
                    Page = string.IsNullOrWhiteSpace(c.PageDescription) ? "Auto" : c.PageDescription,
                    PageMark = c.PageMark <= 0 ? 1 : c.PageMark
                })
                .OrderBy(g => g.Key.Book)
                .ThenBy(g => g.Key.PageMark)
                .Select(g => new
                {
                    book = g.Key.Book,
                    page = g.Key.Page,
                    pageMark = g.Key.PageMark,
                    macros = g.Select(c => new
                    {
                        circuit = c.CircuitIdentification,
                        macroName = c.MacroName,
                        macroId = c.MacroId,
                        power = c.LoadPower,
                        importStatus = c.ImportStatus
                    }).ToList()
                })
                .ToList();
        }

        private object BuildSummary(ProjectConfiguration project, List<CircuitConfiguration> circuits)
        {
            int pending = circuits.Count(c => ExcelConfigurationStore.IsPendingImportStatus(c.ImportStatus));
            decimal totalPower = circuits.Sum(c => c.LoadPower);

            return new
            {
                totalCircuits = circuits.Count,
                pendingCircuits = pending,
                totalPower = totalPower,
                nextPage = circuits.Count == 0 ? 1 : circuits.Max(c => c.PageMark == 0 ? 1 : c.PageMark),
                commandVoltage = project.CommandVoltage,
                powerVoltage = project.PowerVoltage
            };
        }

        private CircuitConfiguration ToCircuit(CircuitDto dto, ProjectConfiguration project, Guid? existingId)
        {
            if (string.IsNullOrWhiteSpace(dto.CircuitIdentification))
            {
                throw new InvalidOperationException("Enter the circuit identification.");
            }

            decimal power = NormalizePower(dto.LoadPower, dto.PowerUnit);
            decimal powerFactor = dto.PowerFactor <= 0 ? 0.92m : dto.PowerFactor;
            decimal voltage = dto.Voltage > 0 ? dto.Voltage : project.PowerVoltage;
            string powerUnit = string.IsNullOrWhiteSpace(dto.PowerUnit) ? "kW" : dto.PowerUnit.Trim();
            string phaseMode = string.IsNullOrWhiteSpace(dto.PhaseMode) ? "tri" : dto.PhaseMode.Trim();
            decimal current = 0;

            if (power > 0 && voltage > 0)
            {
                current = string.Equals(phaseMode, "mono", StringComparison.OrdinalIgnoreCase)
                    ? CircuitCurrentCalculator.CalculateSinglePhaseCurrent(power, voltage, powerFactor)
                    : CircuitCurrentCalculator.CalculateThreePhaseCurrent(power, voltage, powerFactor);
            }

            CircuitConfiguration circuit = new CircuitConfiguration
            {
                Id = existingId ?? Guid.NewGuid(),
                MacroName = Safe(dto.MacroName),
                MacroId = dto.MacroId,
                MacroType = Safe(dto.MacroType),
                CircuitIdentification = Safe(dto.CircuitIdentification),
                LoadPower = power,
                PowerUnit = powerUnit,
                PhaseMode = phaseMode,
                PowerFactor = powerFactor,
                Voltage = voltage,
                Current = current,
                Manufacturer = Safe(dto.Manufacturer),
                ManufacturerPartReference = Safe(dto.ManufacturerPartReference),
                ComponentLibraryPath = Safe(dto.ComponentLibraryPath),
                CircuitDescription = Safe(dto.CircuitDescription),
                PositionX = dto.PositionX,
                PositionY = dto.PositionY,
                PageMark = dto.PageMark <= 0 ? 1 : dto.PageMark,
                PageTag = Safe(dto.PageTag),
                PageFileType = NormalizeFileType(dto.PageFileType),
                PageMode = Safe(dto.PageMode),
                PageDescription = Safe(dto.PageDescription),
                BookMark = dto.BookMark <= 0 ? 1 : dto.BookMark,
                BookDescription = Safe(dto.BookDescription),
                Quantity = dto.Quantity <= 0 ? 1 : dto.Quantity,
                OverflowHandlingMode = IsSqlBusPlacementMode(dto) ? "current" : (string.IsNullOrWhiteSpace(dto.OverflowHandlingMode) ? "current" : Safe(dto.OverflowHandlingMode)),
                SelectedPlacementPlan = IsSqlBusPlacementMode(dto) ? new List<SelectedPlacementPlanItem>() : CloneSelectedPlacementPlan(dto.SelectedPlacementPlan),
                SelectedPlacementPlanVersion = IsSqlBusPlacementMode(dto) ? string.Empty : Safe(dto.SelectedPlacementPlanVersion),
                SelectedPlacementPlanGeneratedAt = IsSqlBusPlacementMode(dto) ? string.Empty : Safe(dto.SelectedPlacementPlanGeneratedAt),
                PlacementSource = IsSqlBusPlacementMode(dto) ? string.Empty : Safe(dto.PlacementSource),
                SqlPlacementOffsetX = dto.SqlPlacementOffsetX,
                SqlPlacementOffsetY = dto.SqlPlacementOffsetY,
                SqlPlacementDiagnosticJson = IsSqlBusPlacementMode(dto) ? string.Empty : Safe(dto.SqlPlacementDiagnosticJson),
                ImportStatus = "Pending",
                MacroVariables = CloneMacroVariables(dto.MacroVariables)
            };

            ApplyManufacturerSuggestion(circuit);

            return circuit;
        }

        private static bool IsSqlBusPlacementMode(CircuitDto dto)
        {
            return dto != null && string.Equals(dto.PositionMode, "sql-bus-alignment", StringComparison.OrdinalIgnoreCase);
        }

        private SingleMacroPlacementPlan ApplySqlBusPlacementIfRequested(CircuitConfiguration circuit, CircuitDto dto)
        {
            if (circuit == null || dto == null || !string.Equals(dto.PositionMode, "sql-bus-alignment", StringComparison.OrdinalIgnoreCase))
            {
                return null;
            }

            try
            {
                int projectId = dto.ProjectId > 0 ? dto.ProjectId : SafeGetProjectId(TryGetCurrentProject());
                ProjectRstSqlBusAuditRequest request = new ProjectRstSqlBusAuditRequest
                {
                    ProjectId = projectId,
                    PageFileId = dto.PageFileId,
                    PageMark = dto.PageMark > 0 ? dto.PageMark : circuit.PageMark,
                    PageFileType = dto.PageFileType,
                    PageDwgPath = Safe(dto.PageDwgPath),
                    PageName = Safe(dto.PageDescription),
                    PageTag = Safe(dto.PageTag),
                    TargetPhases = new List<string> { "R", "S", "T" }
                };

                ProjectRstSqlBusAuditResult audit = new ProjectRstSqlBusReader(application).Audit(request);
                MacroGeometryResult geometryResult = null;
                try
                {
                    geometryResult = new MacroGeometryService().GetGeometryByMacroId(circuit.MacroId, circuit.MacroName);
                }
                catch
                {
                    geometryResult = null;
                }

                SqlBusAlignmentResult sql = SqlBusPlacementCalculator.Calculate(audit, geometryResult, dto.SqlPlacementOffsetX, dto.SqlPlacementOffsetY, circuit.MacroId, circuit.MacroName, circuit.Quantity, dto.SqlQuantityOverflowMode, dto.SqlQuantityOverflowTargetPageMark, dto.SqlQuantityOverflowTargetPageTag, dto.SqlQuantityOverflowTargetPageDescription);
                ApplyPageAwareSqlQuantitySplit(sql, dto, request);
                circuit.SqlPlacementOffsetX = dto.SqlPlacementOffsetX;
                circuit.SqlPlacementOffsetY = dto.SqlPlacementOffsetY;
                circuit.SqlPlacementDiagnosticJson = serializer.Serialize(sql);
                circuit.PlacementSource = sql.Success ? "sql-server" : "automatic-fallback";

                if (!sql.Success)
                {
                    LogSqlBusPlacement(sql, false);
                    circuit.PlacementSource = "automatic-fallback";
                    if (!dto.AllowSqlPlacementFallback)
                    {
                        throw new InvalidOperationException("SQL bus placement failed: " + sql.Message + " Automatic fallback was not applied. Review the SQL R/S/T diagnostic or enable explicit SQL placement fallback.");
                    }

                    circuit.PlacementSource = "automatic-fallback";
                    return null;
                }

                if (!sql.QuantityPlanAllInsideRBusRange)
                {
                    LogSqlBusPlacement(sql, false);
                    if (!dto.AllowSqlPlacementFallback)
                    {
                        throw new InvalidOperationException("SQL bus placement quantity exceeds R bus horizontal range. Review quantity, spacing, or selected page before exporting.");
                    }

                    return null;
                }

                circuit.PositionX = sql.PositionX;
                circuit.PositionY = sql.PositionY;
                circuit.PageMark = sql.PageMark > 0 ? sql.PageMark : circuit.PageMark;
                circuit.PageTag = FormatPageTag(circuit.PageMark);
                circuit.MacroMinX = sql.MacroMinX;
                circuit.MacroMinY = sql.MacroMinY;
                circuit.MacroMaxX = sql.MacroMaxX;
                circuit.MacroMaxY = sql.MacroMaxY;
                circuit.MacroWidth = sql.MacroWidth;
                circuit.MacroHeight = sql.MacroHeight;
                circuit.PlacementStrategy = "sql-bus-alignment";
                circuit.LayoutCategory = "sql-bus-alignment";
                circuit.PlacementSource = "sql-server";
                LogSqlBusPlacement(sql, true);

                SingleMacroPlacementPlan plan = new SingleMacroPlacementPlan
                {
                    Strategy = "sql-bus-alignment",
                    LayoutCategory = "sql-bus-alignment",
                    InsertX = circuit.PositionX,
                    InsertY = circuit.PositionY,
                    PageMark = circuit.PageMark,
                    Message = sql.Message
                };
                plan.Logs.Add("SQL bus placement applied before Excel Automation export.");
                return plan;
            }
            catch (Exception ex)
            {
                if (!dto.AllowSqlPlacementFallback && ex is InvalidOperationException)
                {
                    throw;
                }

                SqlBusAlignmentResult fallback = new SqlBusAlignmentResult
                {
                    Success = false,
                    Fallback = true,
                    Message = "SQL bus placement failed; automatic placement fallback will be used."
                };
                fallback.Warnings.Add(ex.Message);
                circuit.PlacementSource = "automatic-fallback";
                circuit.SqlPlacementDiagnosticJson = serializer.Serialize(fallback);
                LogSqlBusPlacement(fallback, false);
                if (!dto.AllowSqlPlacementFallback)
                {
                    throw new InvalidOperationException(fallback.Message + " " + ex.Message);
                }

                return null;
            }
        }


        private void ApplyPageAwareSqlQuantitySplit(SqlBusAlignmentResult result, CircuitDto dto, ProjectRstSqlBusAuditRequest baseRequest)
        {
            if (result == null || dto == null || baseRequest == null || !result.Success)
            {
                return;
            }

            int quantity = result.Quantity <= 0 ? 1 : result.Quantity;
            string requestedOverflow = NormalizeSqlQuantityOverflowMode(dto.SqlQuantityOverflowMode);
            if (quantity <= 1 || string.Equals(requestedOverflow, "current-page-only", StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            double minSpacing = result.QuantityMinSpacingX > 0 ? result.QuantityMinSpacingX : Math.Max(55.0, result.MacroWidth + 10.0);
            if (dto.MacroId == 54 || Safe(dto.MacroName).IndexOf("Partida Direta", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                minSpacing = Math.Max(minSpacing, 55.0);
            }
            double preferredSpacing = result.QuantityPreferredSpacingX > 0 ? Math.Max(result.QuantityPreferredSpacingX, minSpacing) : minSpacing;
            SqlQuantityPageBus currentPage = BuildCurrentSqlQuantityPageBus(result);
            if (!currentPage.Valid)
            {
                result.QuantityPlanAllInsideRBusRange = false;
                result.Warnings.Add("SQL split was blocked because the current page does not have a valid R/S/T bus diagnostic.");
                return;
            }

            int firstPageCapacity = CalculateSqlQuantityCapacity(currentPage.AvailableWidth, minSpacing);
            if (quantity <= firstPageCapacity)
            {
                return;
            }

            List<SqlBusPlacementInstance> rebuiltPlan = new List<SqlBusPlacementInstance>();
            int remaining = quantity;
            int globalIndex = 1;
            int pageIndex = 1;

            AddSqlQuantityPageInstances(rebuiltPlan, currentPage, pageIndex, Math.Min(firstPageCapacity, remaining), globalIndex, quantity, preferredSpacing, minSpacing, dto.SqlPlacementOffsetX, dto.SqlPlacementOffsetY);
            remaining -= Math.Min(firstPageCapacity, remaining);
            globalIndex += Math.Min(firstPageCapacity, quantity);

            List<ProjectPageInfo> pages = GetProjectPageInfos();
            int firstContinuationMark = ResolveSqlQuantityFirstContinuationPageMark(result, dto, requestedOverflow);
            int continuationOffset = 0;
            while (remaining > 0)
            {
                pageIndex++;
                int targetPageMark = firstContinuationMark + continuationOffset;
                continuationOffset++;

                ProjectPageInfo targetPage = pages.FirstOrDefault(p => p.Mark == targetPageMark && p.FileType == dto.PageFileType)
                    ?? pages.FirstOrDefault(p => p.Mark == targetPageMark);
                if (targetPage == null)
                {
                    result.QuantityPlanAllInsideRBusRange = false;
                    result.Warnings.Add("SQL split blocked: target page " + targetPageMark.ToString(CultureInfo.InvariantCulture) + " does not exist. Create/select a page with valid R/S/T busbars before importing.");
                    result.QuantityPlan = rebuiltPlan;
                    result.QuantityPagesUsed = pageIndex - 1;
                    return;
                }

                ProjectRstSqlBusAuditRequest pageRequest = new ProjectRstSqlBusAuditRequest
                {
                    ProjectId = baseRequest.ProjectId,
                    PageFileId = targetPage.FileId,
                    PageMark = targetPage.Mark,
                    PageFileType = targetPage.FileType,
                    PageName = targetPage.Description,
                    PageTag = targetPage.Tag,
                    TargetPhases = new List<string> { "R", "S", "T" }
                };
                ProjectRstSqlBusAuditResult pageAudit = new ProjectRstSqlBusReader(application).Audit(pageRequest);
                SqlQuantityPageBus pageBus = BuildSqlQuantityPageBusFromAudit(pageAudit, targetPage, result.MacroWidth);
                if (!pageBus.Valid)
                {
                    result.QuantityPlanAllInsideRBusRange = false;
                    result.Warnings.Add("SQL split blocked: target page " + targetPage.Mark.ToString(CultureInfo.InvariantCulture) + " does not contain a valid R/S/T bus set. " + pageBus.Message);
                    result.QuantityPlan = rebuiltPlan;
                    result.QuantityPagesUsed = pageIndex - 1;
                    return;
                }

                int capacity = CalculateSqlQuantityCapacity(pageBus.AvailableWidth, minSpacing);
                int count = Math.Min(capacity, remaining);
                AddSqlQuantityPageInstances(rebuiltPlan, pageBus, pageIndex, count, globalIndex, quantity, preferredSpacing, minSpacing, dto.SqlPlacementOffsetX, dto.SqlPlacementOffsetY);
                remaining -= count;
                globalIndex += count;
            }

            result.QuantityPlan = rebuiltPlan;
            result.QuantityPlanAllInsideRBusRange = true;
            result.QuantityPagesUsed = rebuiltPlan.Select(i => i.PageMark).Distinct().Count();
            result.QuantityOverflowMode = string.Equals(requestedOverflow, "split-to-selected-page", StringComparison.OrdinalIgnoreCase) ? "split-to-selected-page" : "split-to-next-page";
            result.QuantityOptimizationMode = string.Equals(requestedOverflow, "split-to-selected-page", StringComparison.OrdinalIgnoreCase) ? "compact-center-page-aware-split-selected-page" : "compact-center-page-aware-split-next-page";
            result.QuantityGroupStartX = rebuiltPlan.Count == 0 ? 0 : rebuiltPlan.Min(i => i.PositionX);
            result.QuantityGroupEndX = rebuiltPlan.Count == 0 ? 0 : rebuiltPlan.Max(i => i.PositionX);
            result.QuantityGroupWidth = result.QuantityGroupEndX - result.QuantityGroupStartX;
            result.Warnings.Add("SQL split page-aware plan: each continuation page was audited and each instance uses the R.Y from its own page. Visual minimum spacing was enforced for the starter module.");
        }

        private static string NormalizeSqlQuantityOverflowMode(string mode)
        {
            string value = Safe(mode).ToLowerInvariant();
            if (value == "split-to-next-page" || value == "split-to-selected-page" || value == "current-page-only")
            {
                return value;
            }
            return "current-page-only";
        }

        private static int ResolveSqlQuantityFirstContinuationPageMark(SqlBusAlignmentResult result, CircuitDto dto, string requestedOverflow)
        {
            if (string.Equals(requestedOverflow, "split-to-selected-page", StringComparison.OrdinalIgnoreCase) && dto.SqlQuantityOverflowTargetPageMark > 0)
            {
                return dto.SqlQuantityOverflowTargetPageMark;
            }
            return result.PageMark > 0 ? result.PageMark + 1 : 2;
        }

        private static SqlQuantityPageBus BuildCurrentSqlQuantityPageBus(SqlBusAlignmentResult result)
        {
            SqlQuantityPageBus page = new SqlQuantityPageBus
            {
                Valid = result.R != null && result.R.Found && result.S != null && result.S.Found && result.T != null && result.T.Found,
                PageMark = result.PageMark,
                PageTag = result.PageTag,
                PageDescription = string.Empty,
                ExistingPage = true,
                RY = result.R == null ? 0 : result.R.Y,
                RXMin = result.R == null ? 0 : result.R.XMin,
                RXMax = result.R == null ? 0 : result.R.XMax,
                XOverlapMin = result.XOverlapMin,
                XOverlapMax = result.XOverlapMax
            };
            ApplySqlQuantityAvailableRange(page, result.MacroWidth);
            return page;
        }

        private static SqlQuantityPageBus BuildSqlQuantityPageBusFromAudit(ProjectRstSqlBusAuditResult audit, ProjectPageInfo pageInfo, double macroWidth)
        {
            SqlQuantityPageBus page = new SqlQuantityPageBus
            {
                PageMark = pageInfo == null ? 0 : pageInfo.Mark,
                PageTag = pageInfo == null ? string.Empty : pageInfo.Tag,
                PageDescription = pageInfo == null ? string.Empty : pageInfo.Description,
                ExistingPage = true,
                Valid = false,
                Message = string.Empty
            };
            if (audit == null || !audit.Success)
            {
                page.Message = audit == null ? "SQL audit returned no result." : Safe(audit.Message);
                return page;
            }

            ProjectRstSqlPhaseSummary r = FindPhaseSummary(audit, "R");
            ProjectRstSqlPhaseSummary s = FindPhaseSummary(audit, "S");
            ProjectRstSqlPhaseSummary t = FindPhaseSummary(audit, "T");
            if (!IsValidPhaseSummary(r) || !IsValidPhaseSummary(s) || !IsValidPhaseSummary(t))
            {
                page.Message = "One or more R/S/T main horizontal phase lines were not found on this page.";
                return page;
            }

            double rs = Math.Abs(r.MainHorizontalY - s.MainHorizontalY);
            double st = Math.Abs(s.MainHorizontalY - t.MainHorizontalY);
            double avg = (rs + st) / 2.0;
            if (avg <= 0 || Math.Abs(rs - st) > Math.Max(1.0, avg * 0.30))
            {
                page.Message = "R/S/T spacing is inconsistent on this page.";
                return page;
            }

            page.RY = r.MainHorizontalY;
            page.RXMin = r.MainHorizontalXMin;
            page.RXMax = r.MainHorizontalXMax;
            page.XOverlapMin = Math.Max(r.MainHorizontalXMin, Math.Max(s.MainHorizontalXMin, t.MainHorizontalXMin));
            page.XOverlapMax = Math.Min(r.MainHorizontalXMax, Math.Min(s.MainHorizontalXMax, t.MainHorizontalXMax));
            page.Valid = page.XOverlapMax - page.XOverlapMin >= 20.0;
            if (!page.Valid)
            {
                page.Message = "R/S/T horizontal ranges do not overlap enough on this page.";
                return page;
            }
            ApplySqlQuantityAvailableRange(page, macroWidth);
            return page;
        }

        private static void ApplySqlQuantityAvailableRange(SqlQuantityPageBus page, double macroWidth)
        {
            double sideMargin = macroWidth > 0 ? Math.Max(10.0, macroWidth / 2.0) : 10.0;
            double start = Math.Max(page.RXMin, page.XOverlapMin + sideMargin);
            double end = Math.Min(page.RXMax, page.XOverlapMax - sideMargin);
            if (end <= start)
            {
                start = Math.Max(page.RXMin, page.XOverlapMin);
                end = Math.Min(page.RXMax, page.XOverlapMax);
            }
            page.AvailableStartX = start;
            page.AvailableEndX = end;
            page.AvailableWidth = Math.Max(0, end - start);
        }

        private static ProjectRstSqlPhaseSummary FindPhaseSummary(ProjectRstSqlBusAuditResult audit, string phase)
        {
            return audit == null || audit.Phases == null
                ? null
                : audit.Phases.FirstOrDefault(p => string.Equals(Safe(p.Phase), phase, StringComparison.OrdinalIgnoreCase));
        }

        private static bool IsValidPhaseSummary(ProjectRstSqlPhaseSummary phase)
        {
            return phase != null && phase.HasMainHorizontal && phase.MainHorizontalXMax > phase.MainHorizontalXMin;
        }

        private static int CalculateSqlQuantityCapacity(double availableWidth, double minSpacingX)
        {
            if (availableWidth <= 0 || minSpacingX <= 0)
            {
                return 1;
            }
            return Math.Max(1, (int)Math.Floor(availableWidth / minSpacingX) + 1);
        }

        private static double ResolveSqlQuantityCompactCenterSpacing(int quantity, double preferredSpacingX, double minSpacingX, double availableWidth)
        {
            if (quantity <= 1)
            {
                return Math.Max(preferredSpacingX, minSpacingX);
            }
            double maxBalancedSpacing = Math.Max(preferredSpacingX, preferredSpacingX * 2.5);
            double balancedSpacing = availableWidth > 0 ? availableWidth / (quantity + 1.0) : preferredSpacingX;
            return Math.Max(minSpacingX, Math.Min(maxBalancedSpacing, Math.Max(preferredSpacingX, balancedSpacing)));
        }

        private static double ResolveSqlQuantityCompactCenterStart(double availableStart, double availableEnd, double groupWidth)
        {
            double centerX = (availableStart + availableEnd) / 2.0;
            double firstX = centerX - (groupWidth / 2.0);
            return Math.Max(availableStart, Math.Min(firstX, availableEnd - groupWidth));
        }

        private static void AddSqlQuantityPageInstances(List<SqlBusPlacementInstance> plan, SqlQuantityPageBus page, int pageIndex, int countOnPage, int globalStartIndex, int totalQuantity, double preferredSpacingX, double minSpacingX, double offsetX, double offsetY)
        {
            if (plan == null || page == null || countOnPage <= 0)
            {
                return;
            }
            double spacing = ResolveSqlQuantityCompactCenterSpacing(countOnPage, preferredSpacingX, minSpacingX, page.AvailableWidth);
            double groupWidth = countOnPage <= 1 ? 0 : (countOnPage - 1) * spacing;
            double firstX = ResolveSqlQuantityCompactCenterStart(page.AvailableStartX, page.AvailableEndX, groupWidth);
            for (int i = 0; i < countOnPage; i++)
            {
                int index = globalStartIndex + i;
                double x = (countOnPage <= 1 ? firstX : firstX + (i * spacing)) + offsetX;
                double y = page.RY + offsetY;
                bool inside = x >= page.RXMin && x <= page.RXMax;
                plan.Add(new SqlBusPlacementInstance
                {
                    Index = index,
                    PositionX = x,
                    PositionY = y,
                    RoundedPositionX = (int)Math.Round(x, MidpointRounding.AwayFromZero),
                    RoundedPositionY = (int)Math.Round(y, MidpointRounding.AwayFromZero),
                    InsideRBusRange = inside,
                    PageIndex = pageIndex,
                    PageMark = page.PageMark,
                    PageTag = string.IsNullOrWhiteSpace(page.PageTag) ? FormatPageTag(page.PageMark) : page.PageTag,
                    PageDescription = pageIndex <= 1 ? string.Empty : page.PageDescription,
                    ExistingPage = page.ExistingPage,
                    Warning = inside ? string.Empty : "PositionX is outside R bus horizontal range on page " + page.PageMark.ToString(CultureInfo.InvariantCulture) + "."
                });
            }
        }

        private class SqlQuantityPageBus
        {
            public bool Valid { get; set; }
            public string Message { get; set; }
            public int PageMark { get; set; }
            public string PageTag { get; set; }
            public string PageDescription { get; set; }
            public bool ExistingPage { get; set; }
            public double RY { get; set; }
            public double RXMin { get; set; }
            public double RXMax { get; set; }
            public double XOverlapMin { get; set; }
            public double XOverlapMax { get; set; }
            public double AvailableStartX { get; set; }
            public double AvailableEndX { get; set; }
            public double AvailableWidth { get; set; }
        }

        private void ValidateSelectedPlacementPlanForSave(CircuitDto dto)
        {
            if (dto == null)
            {
                return;
            }

            int itemCount = dto.SelectedPlacementPlan == null ? 0 : dto.SelectedPlacementPlan.Count;
            if (itemCount > 0)
            {
                LogSelectedPlacementPlan("received", dto.OverflowHandlingMode, itemCount, dto.Quantity);
            }

            SelectedPlacementPlanValidationResult validation = new SelectedPlacementPlanValidator()
                .Validate(dto.OverflowHandlingMode, dto.SelectedPlacementPlan, dto.Quantity <= 0 ? 1 : dto.Quantity);
            if (!validation.IsValid)
            {
                LogSelectedPlacementPlan("rejected", dto.OverflowHandlingMode, itemCount, dto.Quantity, validation.Message);
                throw new InvalidOperationException(validation.Message);
            }

            if (SelectedPlacementPlanValidator.RequiresSelectedPlan(dto.OverflowHandlingMode))
            {
                LogSelectedPlacementPlan("accepted", dto.OverflowHandlingMode, itemCount, dto.Quantity);
            }
        }

        private SingleMacroPlacementPlan ApplySelectedPlacementPlanHead(CircuitConfiguration circuit)
        {
            if (circuit == null || !SelectedPlacementPlanValidator.RequiresSelectedPlan(circuit.OverflowHandlingMode))
            {
                return null;
            }

            SelectedPlacementPlanValidationResult validation = new SelectedPlacementPlanValidator()
                .Validate(circuit.OverflowHandlingMode, circuit.SelectedPlacementPlan, circuit.Quantity <= 0 ? 1 : circuit.Quantity);
            if (!validation.IsValid)
            {
                throw new InvalidOperationException(validation.Message);
            }

            SelectedPlacementPlanItem first = circuit.SelectedPlacementPlan
                .OrderBy(item => item.QuantityIndex > 0 ? item.QuantityIndex : item.Index)
                .First();
            ApplySelectedPlacementItem(circuit, first);
            circuit.PlacementStrategy = "selected-placement-plan";
            circuit.LayoutCategory = circuit.OverflowHandlingMode;
            LogSelectedPlacementPlan("accepted-head", circuit, circuit.SelectedPlacementPlan.Count);

            SingleMacroPlacementPlan plan = new SingleMacroPlacementPlan
            {
                Strategy = circuit.PlacementStrategy,
                LayoutCategory = circuit.LayoutCategory,
                InsertX = circuit.PositionX,
                InsertY = circuit.PositionY,
                PageMark = circuit.PageMark,
                Message = "Selected placement plan preserved."
            };
            plan.Logs.Add("Selected placement plan applied without recalculating placement.");
            return plan;
        }

        private int AddCircuitsFromSelectedPlacementPlan(ExcelConfigurationStore store, CircuitConfiguration template)
        {
            if (store == null)
            {
                throw new ArgumentNullException("store");
            }

            if (template == null)
            {
                throw new ArgumentNullException("template");
            }

            List<SelectedPlacementPlanItem> items = template.SelectedPlacementPlan
                .OrderBy(item => item.QuantityIndex > 0 ? item.QuantityIndex : item.Index)
                .ToList();
            int inserted = 0;
            foreach (SelectedPlacementPlanItem item in items)
            {
                CircuitConfiguration circuit = CloneCircuitForPlacement(template, inserted + 1, items.Count);
                circuit.Quantity = 1;
                circuit.OverflowHandlingMode = template.OverflowHandlingMode;
                circuit.SelectedPlacementPlan = new List<SelectedPlacementPlanItem>();
                circuit.SelectedPlacementPlanVersion = template.SelectedPlacementPlanVersion;
                circuit.SelectedPlacementPlanGeneratedAt = template.SelectedPlacementPlanGeneratedAt;
                ApplySelectedPlacementItem(circuit, item);
                circuit.PlacementStrategy = "selected-placement-plan";
                circuit.LayoutCategory = template.OverflowHandlingMode;
                store.AddCircuit(circuit);
                inserted++;
            }

            return inserted;
        }

        private static void ApplySelectedPlacementItem(CircuitConfiguration circuit, SelectedPlacementPlanItem item)
        {
            int page = item.PageNumber > 0 ? item.PageNumber : item.PageId;
            circuit.PositionX = (int)Math.Round(item.X, MidpointRounding.AwayFromZero);
            circuit.PositionY = (int)Math.Round(item.Y, MidpointRounding.AwayFromZero);
            circuit.PageMark = page <= 0 ? circuit.PageMark : page;
            circuit.PageTag = FormatPageTag(circuit.PageMark);
            circuit.MacroWidth = item.Width;
            circuit.MacroHeight = item.Height;
            circuit.MacroMinX = item.BboxMinX;
            circuit.MacroMinY = item.BboxMinY;
            circuit.MacroMaxX = item.BboxMaxX;
            circuit.MacroMaxY = item.BboxMaxY;
        }

        private static void ApplyManufacturerSuggestion(CircuitConfiguration circuit)
        {
            if (!string.IsNullOrWhiteSpace(circuit.ManufacturerPartReference))
            {
                return;
            }

            decimal powerKw = circuit.LoadPower / 1000m;

            circuit.Manufacturer = string.IsNullOrWhiteSpace(circuit.Manufacturer)
                ? "A definir"
                : circuit.Manufacturer;

            if (powerKw <= 1.5m)
            {
                circuit.ManufacturerPartReference = "LC1D09";
            }
            else if (powerKw <= 4m)
            {
                circuit.ManufacturerPartReference = "LC1D18";
            }
            else if (powerKw <= 7.5m)
            {
                circuit.ManufacturerPartReference = "LC1D25";
            }
            else
            {
                circuit.ManufacturerPartReference = "A definir";
            }

            if (string.IsNullOrWhiteSpace(circuit.ComponentLibraryPath))
            {
                circuit.ComponentLibraryPath = "Biblioteca SWE / Componentes / Filtrar por corrente";
            }
        }

        private SingleMacroPlacementPlan ApplyAutomaticPositionIfNeeded(List<CircuitConfiguration> existing, CircuitConfiguration circuit, CircuitDto dto)
        {
            bool manual = string.Equals(dto.PositionMode, "manual", StringComparison.OrdinalIgnoreCase);
            if (manual)
            {
                circuit.PlacementStrategy = "manual";
                circuit.LayoutCategory = "manual";
                SingleMacroPlacementPlan manualPlan = new SingleMacroPlacementPlan
                {
                    Strategy = "manual",
                    LayoutCategory = "manual",
                    InsertX = circuit.PositionX,
                    InsertY = circuit.PositionY,
                    PageMark = circuit.PageMark,
                    Message = "Manual position preserved."
                };
                manualPlan.Logs.Add("Manual position mode; automatic centering skipped.");
                ApplyPageBreakIfNeeded(circuit);
                return manualPlan;
            }

            SingleMacroPlacementPlan smartPlan;
            if (TryApplySmartPlacement(existing, circuit, dto, out smartPlan))
            {
                return smartPlan;
            }

            const int startX = 20;
            const int startY = 20;
            const int stepX = 120;
            const int stepY = 90;
            const int maxX = 620;
            const int maxY = 720;

            int index = existing.Count;
            int perRow = Math.Max(1, ((maxX - startX) / stepX) + 1);
            int rowsPerPage = Math.Max(1, ((maxY - startY) / stepY) + 1);
            int perPage = perRow * rowsPerPage;

            int pageIndex = index / perPage;
            int indexInPage = index % perPage;
            int row = indexInPage / perRow;
            int col = indexInPage % perRow;

            circuit.PositionX = startX + (col * stepX);
            circuit.PositionY = startY + (row * stepY);
            circuit.PageMark = dto.PageMark > 0 ? dto.PageMark + pageIndex : 1 + pageIndex;
            circuit.PlacementStrategy = "legacy-grid";
            circuit.LayoutCategory = "fallback";
            SingleMacroPlacementPlan fallback = new SingleMacroPlacementPlan
            {
                Strategy = "legacy-grid",
                LayoutCategory = "fallback",
                InsertX = circuit.PositionX,
                InsertY = circuit.PositionY,
                PageMark = circuit.PageMark,
                Message = "Smart placement failed; legacy-grid fallback was used."
            };
            fallback.Warnings.Add("Smart placement failed; legacy-grid fallback was used.");
            return fallback;
        }

        private bool TryApplySmartPlacement(List<CircuitConfiguration> existing, CircuitConfiguration circuit, CircuitDto dto, out SingleMacroPlacementPlan plan)
        {
            plan = null;
            if (circuit == null || circuit.MacroId <= 0)
            {
                return false;
            }

            try
            {
                MacroGeometryResult geometryResult = new MacroGeometryService().GetGeometryByMacroId(circuit.MacroId, circuit.MacroName);
                if (!geometryResult.Success || geometryResult.Geometry == null)
                {
                    return false;
                }

                SingleMacroUsableArea area = ResolveSingleMacroUsableArea(geometryResult);
                plan = CalculateSingleMacroPlacement(geometryResult, area, dto.PageMark > 0 ? dto.PageMark : circuit.PageMark);
                ApplySmartPlacement(circuit, geometryResult.Geometry, plan);
                return true;
            }
            catch
            {
                return false;
            }
        }

        private SingleMacroPlacementPlan CalculateSingleMacroPlacement(MacroGeometryResult geometryResult, SingleMacroUsableArea area, int pageMark)
        {
            SingleMacroPlacementPlan plan = new SingleMacroPlacementPlan
            {
                Strategy = "center-single",
                PageMark = pageMark <= 0 ? 1 : pageMark,
                UsableArea = area,
                GeometrySource = ResolveGeometrySource(geometryResult),
                Message = "Macro centered in the selected usable area."
            };
            plan.Logs.Add("Automatic mode selected for single macro.");
            plan.Logs.Add("Usable area source: " + area.Source + " [" + area.MinX + "," + area.MinY + " - " + area.MaxX + "," + area.MaxY + "]");

            BoundingBoxInfo box = geometryResult.BoundingBox;
            OffsetFromInsertionInfo offset = geometryResult.OffsetFromInsertion;
            if (box == null || !box.IsKnown)
            {
                plan.Warnings.Add("Bounding box is unknown; automatic centering is approximate.");
                plan.InsertX = area.CenterX;
                plan.InsertY = area.CenterY;
                return plan;
            }

            plan.WidthRatio = area.Width <= 0 ? 0 : box.Width / area.Width;
            plan.HeightRatio = area.Height <= 0 ? 0 : box.Height / area.Height;
            plan.LayoutCategory = ClassifyLayout(plan.WidthRatio, plan.HeightRatio);

            if (box.Width > area.Width || box.Height > area.Height)
            {
                plan.Warnings.Add("Macro is larger than the usable area; centered insertion may exceed page limits.");
            }

            if (offset != null && offset.IsKnown)
            {
                plan.InsertX = area.CenterX - offset.CenterX;
                plan.InsertY = area.CenterY - offset.CenterY;
                plan.Logs.Add("Using real insertion offsets: center " + offset.CenterX + "," + offset.CenterY);
            }
            else
            {
                plan.InsertX = area.CenterX - (box.MinX + box.Width / 2.0);
                plan.InsertY = area.CenterY - (box.MinY + box.Height / 2.0);
                plan.Warnings.Add("Insertion base is unknown; automatic centering is approximate.");
                plan.Logs.Add("Insertion base unknown; assuming drawing origin as insertion reference.");
                offset = new OffsetFromInsertionInfo
                {
                    MinX = box.MinX,
                    MinY = box.MinY,
                    MaxX = box.MaxX,
                    MaxY = box.MaxY,
                    CenterX = box.MinX + box.Width / 2.0,
                    CenterY = box.MinY + box.Height / 2.0,
                    IsKnown = false
                };
            }

            plan.PredictedBoundingBox = new SingleMacroBox
            {
                MinX = plan.InsertX + offset.MinX,
                MinY = plan.InsertY + offset.MinY,
                MaxX = plan.InsertX + offset.MaxX,
                MaxY = plan.InsertY + offset.MaxY
            };

            if (plan.PredictedBoundingBox.MinX < area.MinX ||
                plan.PredictedBoundingBox.MinY < area.MinY ||
                plan.PredictedBoundingBox.MaxX > area.MaxX ||
                plan.PredictedBoundingBox.MaxY > area.MaxY)
            {
                plan.Warnings.Add("Predicted bounding box exceeds the usable area.");
            }

            plan.Logs.Add("Calculated insert position: " + plan.InsertX + "," + plan.InsertY);
            plan.Logs.Add("Predicted bounding box: " + plan.PredictedBoundingBox.MinX + "," + plan.PredictedBoundingBox.MinY + " - " + plan.PredictedBoundingBox.MaxX + "," + plan.PredictedBoundingBox.MaxY);
            return plan;
        }

        private PageLayoutProfile BuildPageLayoutProfile(MacroGeometry geometry)
        {
            UserConfigurationsStore configurationStore = new UserConfigurationsStore();
            UserConfigurations configurations = configurationStore.Load();
            PageLayoutProfile profile = configurationStore.ToPageLayoutProfile(configurations);

            if (configurations.UseFullPageAutomatically && !configurations.UseCustomUsableArea && geometry != null)
            {
                if (geometry.SourcePageGridWidth.HasValue && geometry.SourcePageGridWidth.Value > 0)
                {
                    profile.UsableMinX = 0;
                    profile.UsableMaxXValue = geometry.SourcePageGridWidth.Value;
                    profile.UsableWidth = geometry.SourcePageGridWidth.Value;
                }

                if (geometry.SourcePageGridHeight.HasValue && geometry.SourcePageGridHeight.Value > 0)
                {
                    profile.UsableMinY = 0;
                    profile.UsableMaxYValue = geometry.SourcePageGridHeight.Value;
                    profile.UsableHeight = geometry.SourcePageGridHeight.Value;
                }
            }

            return profile;
        }

        private SingleMacroUsableArea ResolveSingleMacroUsableArea(MacroGeometryResult geometryResult)
        {
            UserConfigurationsStore configurationStore = new UserConfigurationsStore();
            UserConfigurations configurations = configurationStore.Load();

            if (configurations.UseCustomUsableArea && configurations.UsableMaxX > configurations.UsableMinX && configurations.UsableMaxY > configurations.UsableMinY)
            {
                return new SingleMacroUsableArea
                {
                    MinX = configurations.UsableMinX,
                    MinY = configurations.UsableMinY,
                    MaxX = configurations.UsableMaxX,
                    MaxY = configurations.UsableMaxY,
                    Source = "configuration"
                };
            }

            if (geometryResult != null && geometryResult.PageLimits != null && geometryResult.PageLimits.IsKnown)
            {
                return new SingleMacroUsableArea
                {
                    MinX = geometryResult.PageLimits.MinX,
                    MinY = geometryResult.PageLimits.MinY,
                    MaxX = geometryResult.PageLimits.MaxX,
                    MaxY = geometryResult.PageLimits.MaxY,
                    Source = geometryResult.PageLimits.Source ?? "dxf-page-limits"
                };
            }

            if (configurations.UsableWidth > 0 && configurations.UsableHeight > 0)
            {
                return new SingleMacroUsableArea
                {
                    MinX = configurations.UsableMinX,
                    MinY = configurations.UsableMinY,
                    MaxX = configurations.UsableMinX + configurations.UsableWidth,
                    MaxY = configurations.UsableMinY + configurations.UsableHeight,
                    Source = "legacy-configuration-width-height"
                };
            }

            return new SingleMacroUsableArea
            {
                MinX = 0,
                MinY = 0,
                MaxX = 420,
                MaxY = 297,
                Source = "technical-fallback"
            };
        }

        private static void ApplySmartPlacement(CircuitConfiguration circuit, MacroGeometry geometry, SingleMacroPlacementPlan placement)
        {
            circuit.PositionX = (int)Math.Round(placement.InsertX, MidpointRounding.AwayFromZero);
            circuit.PositionY = (int)Math.Round(placement.InsertY, MidpointRounding.AwayFromZero);
            circuit.PageMark = placement.PageMark <= 0 ? circuit.PageMark : placement.PageMark;
            circuit.MacroWidth = geometry.Width;
            circuit.MacroHeight = geometry.Height;
            circuit.MacroMinX = geometry.MinX;
            circuit.MacroMinY = geometry.MinY;
            circuit.MacroMaxX = geometry.MaxX;
            circuit.MacroMaxY = geometry.MaxY;
            circuit.PlacementStrategy = placement.Strategy;
            circuit.LayoutCategory = placement.LayoutCategory;
        }

        private static void ApplySmartPlacement(CircuitConfiguration circuit, MacroGeometry geometry, MacroPlacement placement)
        {
            circuit.PositionX = (int)Math.Round(placement.PositionX, MidpointRounding.AwayFromZero);
            circuit.PositionY = (int)Math.Round(placement.PositionY, MidpointRounding.AwayFromZero);
            circuit.PageMark = placement.PageMark <= 0 ? circuit.PageMark : placement.PageMark;
            circuit.MacroWidth = geometry.Width;
            circuit.MacroHeight = geometry.Height;
            circuit.MacroMinX = geometry.MinX;
            circuit.MacroMinY = geometry.MinY;
            circuit.MacroMaxX = geometry.MaxX;
            circuit.MacroMaxY = geometry.MaxY;
            circuit.PlacementStrategy = placement.Strategy;
            circuit.LayoutCategory = placement.LayoutCategory;
        }

        private static void ApplyPlacementItem(CircuitConfiguration circuit, MacroGeometry geometry, PlacementItem item, PlacementPlan plan, int pageMark)
        {
            circuit.PositionX = (int)Math.Round(item.InsertX, MidpointRounding.AwayFromZero);
            circuit.PositionY = (int)Math.Round(item.InsertY, MidpointRounding.AwayFromZero);
            circuit.PageMark = pageMark <= 0 ? 1 : pageMark;
            circuit.MacroWidth = geometry.Width;
            circuit.MacroHeight = geometry.Height;
            circuit.MacroMinX = geometry.MinX;
            circuit.MacroMinY = geometry.MinY;
            circuit.MacroMaxX = geometry.MaxX;
            circuit.MacroMaxY = geometry.MaxY;
            circuit.PlacementStrategy = plan.Strategy;
            circuit.LayoutCategory = ClassifyLayout(plan.UsableArea.Width <= 0 ? 0 : plan.MacroWidth / plan.UsableArea.Width, plan.UsableArea.Height <= 0 ? 0 : plan.MacroHeight / plan.UsableArea.Height);
        }

        private static MacroGeometryInput ToMacroGeometryInput(MacroGeometryResult result)
        {
            return new MacroGeometryInput
            {
                BoundingBox = result.BoundingBox,
                OffsetFromInsertion = result.OffsetFromInsertion,
                Source = ResolveGeometrySource(result)
            };
        }

        private static UsableArea ToDomainUsableArea(SingleMacroUsableArea area)
        {
            return new UsableArea
            {
                MinX = area.MinX,
                MinY = area.MinY,
                MaxX = area.MaxX,
                MaxY = area.MaxY,
                Source = area.Source
            };
        }

        private static string ResolveGeometrySource(MacroGeometryResult result)
        {
            if (result == null)
            {
                return "unknown";
            }

            string source = result.BoundingBox != null && !string.IsNullOrWhiteSpace(result.BoundingBox.Source)
                ? result.BoundingBox.Source
                : result.Source;
            if (result.InsertionBase != null && result.InsertionBase.IsKnown)
            {
                source = string.IsNullOrWhiteSpace(source) ? result.InsertionBase.Source : source + "+ODA-DXF";
            }

            if (result.FromCache)
            {
                source = "cache:" + source;
            }

            return string.IsNullOrWhiteSpace(source) ? "unknown" : source;
        }

        private static string ClassifyLayout(double widthRatio, double heightRatio)
        {
            if (widthRatio >= 0.80 || heightRatio >= 0.75) return "full-page";
            if (widthRatio >= 0.60 || heightRatio >= 0.60) return "large";
            if (widthRatio >= 0.35 || heightRatio >= 0.35) return "medium";
            return "small";
        }

        private static CircuitConfiguration CloneCircuitForPlacement(CircuitConfiguration source, int copyIndex, int totalCopies)
        {
            string suffix = totalCopies > 1 ? " " + copyIndex.ToString(CultureInfo.InvariantCulture) : string.Empty;
            return new CircuitConfiguration
            {
                MacroName = source.MacroName,
                MacroId = source.MacroId,
                MacroType = source.MacroType,
                CircuitIdentification = source.CircuitIdentification + suffix,
                LoadPower = source.LoadPower,
                PowerUnit = source.PowerUnit,
                PhaseMode = source.PhaseMode,
                PowerFactor = source.PowerFactor,
                Voltage = source.Voltage,
                Current = source.Current,
                Manufacturer = source.Manufacturer,
                ManufacturerPartReference = source.ManufacturerPartReference,
                ComponentLibraryPath = source.ComponentLibraryPath,
                CircuitDescription = source.CircuitDescription,
                PositionX = source.PositionX,
                PositionY = source.PositionY,
                PageMark = source.PageMark,
                PageTag = source.PageTag,
                PageFileType = source.PageFileType,
                PageMode = source.PageMode,
                PageDescription = source.PageDescription,
                BookMark = source.BookMark,
                BookDescription = source.BookDescription,
                MacroWidth = source.MacroWidth,
                MacroHeight = source.MacroHeight,
                MacroMinX = source.MacroMinX,
                MacroMinY = source.MacroMinY,
                MacroMaxX = source.MacroMaxX,
                MacroMaxY = source.MacroMaxY,
                PlacementStrategy = source.PlacementStrategy,
                LayoutCategory = source.LayoutCategory,
                PlacementSource = source.PlacementSource,
                SqlPlacementOffsetX = source.SqlPlacementOffsetX,
                SqlPlacementOffsetY = source.SqlPlacementOffsetY,
                SqlPlacementDiagnosticJson = source.SqlPlacementDiagnosticJson,
                Quantity = source.Quantity,
                OverflowHandlingMode = source.OverflowHandlingMode,
                SelectedPlacementPlan = CloneSelectedPlacementPlan(source.SelectedPlacementPlan),
                SelectedPlacementPlanVersion = source.SelectedPlacementPlanVersion,
                SelectedPlacementPlanGeneratedAt = source.SelectedPlacementPlanGeneratedAt,
                ImportStatus = "Pending",
                MacroVariables = CloneMacroVariables(source.MacroVariables)
            };
        }

        private void ApplyPageBreakIfNeeded(CircuitConfiguration circuit)
        {
            const int maxX = 620;
            const int maxY = 720;

            if (circuit.PositionX > maxX || circuit.PositionY > maxY)
            {
                circuit.PageMark = circuit.PageMark <= 0 ? 2 : circuit.PageMark + 1;
                circuit.PageTag = FormatPageTag(circuit.PageMark);
                circuit.PositionX = 20;
                circuit.PositionY = 20;
            }
        }

        private static string FormatPageTag(int mark)
        {
            return mark <= 0 ? string.Empty : mark.ToString("00", CultureInfo.InvariantCulture);
        }

        private static List<MacroVariableAssignment> CloneMacroVariables(List<MacroVariableAssignment> variables)
        {
            return (variables ?? new List<MacroVariableAssignment>())
                .Where(v => v != null)
                .Select(v => new MacroVariableAssignment
                {
                    Name = Safe(v.Name),
                    Value = Safe(v.Value),
                    Source = Safe(v.Source),
                    EntityType = Safe(v.EntityType),
                    Handle = Safe(v.Handle),
                    Layer = Safe(v.Layer),
                    ComponentTag = Safe(v.ComponentTag),
                    ComponentName = Safe(v.ComponentName),
                    PreviewPath = Safe(v.PreviewPath),
                    Line = v.Line,
                    IsSavedOnly = v.IsSavedOnly,
                    Warning = Safe(v.Warning)
                })
                .ToList();
        }

        private static List<SelectedPlacementPlanItem> CloneSelectedPlacementPlan(List<SelectedPlacementPlanItem> items)
        {
            return (items ?? new List<SelectedPlacementPlanItem>())
                .Where(item => item != null)
                .Select(item => new SelectedPlacementPlanItem
                {
                    Index = item.Index,
                    QuantityIndex = item.QuantityIndex,
                    MacroId = item.MacroId,
                    MacroName = Safe(item.MacroName),
                    PageNumber = item.PageNumber,
                    PageId = item.PageId,
                    X = item.X,
                    Y = item.Y,
                    Width = item.Width,
                    Height = item.Height,
                    BboxMinX = item.BboxMinX,
                    BboxMinY = item.BboxMinY,
                    BboxMaxX = item.BboxMaxX,
                    BboxMaxY = item.BboxMaxY,
                    FitsUsableArea = item.FitsUsableArea,
                    Source = Safe(item.Source),
                    PlacementMode = Safe(item.PlacementMode),
                    DrawingMode = Safe(item.DrawingMode)
                })
                .ToList();
        }

        private void LogSelectedPlacementPlan(string status, CircuitConfiguration circuit, int exportedOrAppliedCount)
        {
            if (circuit == null)
            {
                return;
            }

            LogSelectedPlacementPlan(status, circuit.OverflowHandlingMode, circuit.SelectedPlacementPlan == null ? 0 : circuit.SelectedPlacementPlan.Count, circuit.Quantity, "rows=" + exportedOrAppliedCount.ToString(CultureInfo.InvariantCulture));
        }

        private void LogSelectedPlacementPlan(string status, string overflowHandlingMode, int itemCount, int quantity, string detail = "")
        {
            try
            {
                string folder = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "SKA",
                    "Automation_API");
                Directory.CreateDirectory(folder);
                string path = Path.Combine(folder, "selected-placement-plan.log");
                string line = DateTime.Now.ToString("s", CultureInfo.InvariantCulture)
                    + " status=" + Safe(status)
                    + " overflowHandlingMode=" + Safe(overflowHandlingMode)
                    + " itemCount=" + itemCount.ToString(CultureInfo.InvariantCulture)
                    + " quantity=" + quantity.ToString(CultureInfo.InvariantCulture)
                    + (string.IsNullOrWhiteSpace(detail) ? string.Empty : " detail=" + Safe(detail))
                    + Environment.NewLine;
                File.AppendAllText(path, line);
            }
            catch
            {
            }
        }

        private void LogSqlBusPlacement(SqlBusAlignmentResult result, bool applied)
        {
            try
            {
                string folder = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "SKA",
                    "Automation_API");
                Directory.CreateDirectory(folder);
                string path = Path.Combine(folder, "sql-bus-placement.log");
                List<string> lines = new List<string>
                {
                    "[SQL BUS PLACEMENT]",
                    "timestamp=" + DateTime.Now.ToString("s", CultureInfo.InvariantCulture),
                    "enabled=true",
                    "applied=" + applied.ToString(CultureInfo.InvariantCulture),
                    "source=" + Safe(result == null ? string.Empty : result.Source),
                    "databaseName=" + Safe(result == null ? string.Empty : result.DatabaseName),
                    "projectId=" + (result == null ? 0 : result.ProjectId).ToString(CultureInfo.InvariantCulture),
                    "pageFileId=" + (result == null ? 0 : result.PageFileId).ToString(CultureInfo.InvariantCulture),
                    "pageMark=" + (result == null ? 0 : result.PageMark).ToString(CultureInfo.InvariantCulture),
                    "R.Y=" + F(result == null || result.R == null ? 0 : result.R.Y) + " R.X=" + F(result == null || result.R == null ? 0 : result.R.XMin) + "-" + F(result == null || result.R == null ? 0 : result.R.XMax),
                    "S.Y=" + F(result == null || result.S == null ? 0 : result.S.Y) + " S.X=" + F(result == null || result.S == null ? 0 : result.S.XMin) + "-" + F(result == null || result.S == null ? 0 : result.S.XMax),
                    "T.Y=" + F(result == null || result.T == null ? 0 : result.T.Y) + " T.X=" + F(result == null || result.T == null ? 0 : result.T.XMin) + "-" + F(result == null || result.T == null ? 0 : result.T.XMax),
                    "selectedAnchor=" + Safe(result == null ? string.Empty : result.SelectedAnchor),
                    "pageAnchorX=" + F(result == null ? 0 : result.PageAnchorX),
                    "pageAnchorY=" + F(result == null ? 0 : result.PageAnchorY),
                    "projectR.X=" + F(result == null ? 0 : result.ProjectRX),
                    "projectR.Y=" + F(result == null ? 0 : result.ProjectRY),
                    "projectRSource=" + Safe(result == null ? string.Empty : result.ProjectRSource),
                    "anchorRuleName=" + Safe(result == null ? string.Empty : result.AnchorRuleName),
                    "macroAnchorXRelativeToExportPosition=" + F(result == null ? 0 : result.MacroAnchorXRelativeToExportPosition),
                    "macroAnchorYRelativeToExportPosition=" + F(result == null ? 0 : result.MacroAnchorYRelativeToExportPosition),
                    "macroR.RelativeX=" + F(result == null ? 0 : result.MacroRRelativeX),
                    "macroR.RelativeY=" + F(result == null ? 0 : result.MacroRRelativeY),
                    "deltaR=" + F(result == null ? 0 : result.DeltaR),
                    "deltaS=" + F(result == null ? 0 : result.DeltaS),
                    "deltaT=" + F(result == null ? 0 : result.DeltaT),
                    "macroAnchorSource=" + Safe(result == null ? string.Empty : result.MacroAnchorSource),
                    "defaultOffsetX=" + F(result == null ? 0 : result.DefaultOffsetX),
                    "defaultOffsetY=" + F(result == null ? 0 : result.DefaultOffsetY),
                    "userOffsetX=" + F(result == null ? 0 : result.UserOffsetX),
                    "userOffsetY=" + F(result == null ? 0 : result.UserOffsetY),
                    "offsetX=" + F(result == null ? 0 : result.OffsetX),
                    "offsetY=" + F(result == null ? 0 : result.OffsetY),
                    "finalPositionXRaw=" + F(result == null ? 0 : result.FinalPositionX),
                    "finalPositionYRaw=" + F(result == null ? 0 : result.FinalPositionY),
                    "finalPositionX=" + (result == null ? 0 : result.PositionX).ToString(CultureInfo.InvariantCulture),
                    "finalPositionY=" + (result == null ? 0 : result.PositionY).ToString(CultureInfo.InvariantCulture),
                    "fallback=" + (result == null || result.Fallback || !applied).ToString(CultureInfo.InvariantCulture),
                    "message=" + Safe(result == null ? string.Empty : result.Message),
                    "warnings=" + (result == null || result.Warnings == null ? string.Empty : string.Join(" | ", result.Warnings.ToArray()))
                };
                File.AppendAllText(path, string.Join(Environment.NewLine, lines.ToArray()) + Environment.NewLine);
            }
            catch
            {
            }
        }

        private static string F(double value)
        {
            return value.ToString("0.###", CultureInfo.InvariantCulture);
        }

        private T ConvertPayload<T>(object payload) where T : new()
        {
            if (payload == null)
            {
                return new T();
            }

            string json = serializer.Serialize(payload);
            return serializer.Deserialize<T>(json);
        }

        private string ExtractSymbolCode(object payload)
        {
            if (payload == null)
            {
                return string.Empty;
            }

            string json = SerializePayloadForLog(payload);
            try
            {
                Dictionary<string, object> values = serializer.Deserialize<Dictionary<string, object>>(json);
                if (values != null)
                {
                    foreach (KeyValuePair<string, object> item in values)
                    {
                        if (string.Equals(item.Key, "symbolCode", StringComparison.OrdinalIgnoreCase)
                            || string.Equals(item.Key, "technicalCode", StringComparison.OrdinalIgnoreCase))
                        {
                            return Safe(Convert.ToString(item.Value, CultureInfo.InvariantCulture));
                        }
                    }
                }
            }
            catch
            {
            }

            try
            {
                SymbolPreviewDiagnosticDto dto = serializer.Deserialize<SymbolPreviewDiagnosticDto>(json);
                return Safe(FirstNonEmpty(dto == null ? null : dto.SymbolCode, dto == null ? null : dto.symbolCode));
            }
            catch
            {
                return string.Empty;
            }
        }

        private string SerializePayloadForLog(object payload)
        {
            try
            {
                return payload == null ? string.Empty : serializer.Serialize(payload);
            }
            catch (Exception ex)
            {
                return "(payload serialization failed: " + ex.Message + ")";
            }
        }

        private void LogSymbolPreviewRuntime(string action, string rawPayload, string symbolCode, object result)
        {
            try
            {
                string folder = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "SKA",
                    "Automation_API");
                Directory.CreateDirectory(folder);
                string path = Path.Combine(folder, "symbol-preview-runtime-debug.log");

                RuntimePreviewPaths paths = BuildRuntimePreviewPaths(symbolCode);
                string selectedDwg = paths.SelectedDwgPath;
                string selectedOda = paths.SelectedOdaPath;
                string shortError = string.Empty;

                SymbolPreviewDiagnosticResult diagnostic = result as SymbolPreviewDiagnosticResult;
                if (diagnostic != null)
                {
                    selectedDwg = FirstNonEmpty(diagnostic.SelectedDwgPath, FirstNonEmpty(diagnostic.ExpectedDwgPath, selectedDwg));
                    selectedOda = FirstNonEmpty(diagnostic.SelectedOdaPath, FirstNonEmpty(diagnostic.OdaExecutablePath, selectedOda));
                    shortError = diagnostic.Success ? string.Empty : FirstNonEmpty(diagnostic.ErrorMessage, diagnostic.ConversionMessage);
                }

                SymbolPreviewResult preview = result as SymbolPreviewResult;
                if (preview != null)
                {
                    selectedDwg = FirstNonEmpty(preview.SelectedDwgPath, FirstNonEmpty(preview.DwgPath, selectedDwg));
                    selectedOda = FirstNonEmpty(preview.SelectedOdaPath, selectedOda);
                    shortError = preview.Success ? string.Empty : preview.ErrorMessage;
                }

                if (string.IsNullOrWhiteSpace(selectedOda))
                {
                    selectedOda = new OdaPathResolver().Resolve() ?? string.Empty;
                }

                string text =
                    "---- " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture) + " ----" + Environment.NewLine +
                    "action=" + (action ?? string.Empty) + Environment.NewLine +
                    "receivedPayloadRaw=" + (rawPayload ?? string.Empty) + Environment.NewLine +
                    "parsedSymbolCode=" + (symbolCode ?? string.Empty) + Environment.NewLine +
                    "AppDomain.CurrentDomain.BaseDirectory=" + (AppDomain.CurrentDomain.BaseDirectory ?? string.Empty) + Environment.NewLine +
                    "Environment.CurrentDirectory=" + Directory.GetCurrentDirectory() + Environment.NewLine +
                    "Assembly.GetExecutingAssembly().Location=" + typeof(ExaBridge).Assembly.Location + Environment.NewLine +
                    "ApplicationDataFolder=" + paths.ApplicationDataFolder + Environment.NewLine +
                    "testedBlockPaths=" + string.Join(" | ", paths.TestedBlockPaths) + Environment.NewLine +
                    "selectedDwgPath=" + (selectedDwg ?? string.Empty) + Environment.NewLine +
                    "testedOdaPaths=" + string.Join(" | ", paths.TestedOdaPaths) + Environment.NewLine +
                    "selectedOdaPath=" + (selectedOda ?? string.Empty) + Environment.NewLine +
                    "error=" + (shortError ?? string.Empty) + Environment.NewLine;

                File.AppendAllText(path, text);
            }
            catch
            {
            }
        }

        private static RuntimePreviewPaths BuildRuntimePreviewPaths(string symbolCode)
        {
            RuntimePreviewPaths result = new RuntimePreviewPaths();
            List<string> appFolders = new List<string>();
            AddCandidate(appFolders, AppPaths.GetSavedApplicationDataFolder());
            try
            {
                UserConfigurations configurations = new UserConfigurationsStore().Load();
                AddCandidate(appFolders, configurations == null ? null : configurations.ApplicationDataFolder);
            }
            catch
            {
            }

            AddCandidate(appFolders, Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
                "SOLIDWORKS Electrical 2025"));

            result.ApplicationDataFolder = appFolders.FirstOrDefault(Directory.Exists) ?? appFolders.FirstOrDefault() ?? string.Empty;
            if (!string.IsNullOrWhiteSpace(symbolCode))
            {
                foreach (string appFolder in appFolders)
                {
                    string blockFolder = Path.Combine(appFolder, "Block");
                    foreach (string extension in new[] { ".dwg", ".DWG", ".ewg", ".EWG" })
                    {
                        string candidate = Path.Combine(blockFolder, symbolCode + extension);
                        bool exists = File.Exists(candidate);
                        result.TestedBlockPaths.Add(candidate + " exists=" + exists);
                        if (exists && string.IsNullOrWhiteSpace(result.SelectedDwgPath))
                        {
                            result.SelectedDwgPath = candidate;
                        }
                    }
                }
            }

            foreach (string candidate in new OdaPathResolver().GetDirectCandidates())
            {
                bool exists = File.Exists(candidate);
                result.TestedOdaPaths.Add(candidate + " exists=" + exists);
                if (exists && string.IsNullOrWhiteSpace(result.SelectedOdaPath))
                {
                    result.SelectedOdaPath = candidate;
                }
            }

            return result;
        }

        private static void AddCandidate(List<string> candidates, string value)
        {
            if (!string.IsNullOrWhiteSpace(value) && !candidates.Contains(value, StringComparer.OrdinalIgnoreCase))
            {
                candidates.Add(value);
            }
        }

        private static string FirstNonEmpty(string first, string second)
        {
            return string.IsNullOrWhiteSpace(first) ? (second ?? string.Empty) : first;
        }

        private static Guid ParseGuid(string value, string error)
        {
            Guid id;
            if (!Guid.TryParse(value, out id))
            {
                throw new InvalidOperationException(error);
            }

            return id;
        }

        private static string Safe(string value)
        {
            return string.IsNullOrWhiteSpace(value) ? string.Empty : value.Trim();
        }

        private static decimal NormalizePower(decimal value, string unit)
        {
            if (value <= 0)
            {
                return 0;
            }

            if (string.Equals(unit, "kW", StringComparison.OrdinalIgnoreCase))
            {
                return value * 1000m;
            }

            if (string.Equals(unit, "CV", StringComparison.OrdinalIgnoreCase))
            {
                return decimal.Round(value * 735.5m, 2, MidpointRounding.AwayFromZero);
            }

            return value;
        }

        private class ActiveProjectInfo
        {
            public IEwProjectX ProjectObject { get; set; }
            public int ProjectId { get; set; }
            public string ProjectName { get; set; }
            public string Source { get; set; }
            public string Debug { get; set; }
        }

        private class ProjectListItem
        {
            public int ProjectId { get; set; }
            public string ProjectName { get; set; }
        }

        private class ProjectPageInfo
        {
            public int Mark { get; set; }
            public string Tag { get; set; }
            public int FileId { get; set; }
            public int FileType { get; set; }
            public string Description { get; set; }
        }

        private class SingleMacroPlacementPlan
        {
            public double InsertX { get; set; }
            public double InsertY { get; set; }
            public int PageMark { get; set; }
            public string Strategy { get; set; }
            public string LayoutCategory { get; set; }
            public double WidthRatio { get; set; }
            public double HeightRatio { get; set; }
            public string GeometrySource { get; set; }
            public SingleMacroUsableArea UsableArea { get; set; }
            public SingleMacroBox PredictedBoundingBox { get; set; }
            public string Message { get; set; }
            public List<string> Warnings { get; set; }
            public List<string> Logs { get; set; }

            public SingleMacroPlacementPlan()
            {
                Warnings = new List<string>();
                Logs = new List<string>();
                UsableArea = new SingleMacroUsableArea();
                PredictedBoundingBox = new SingleMacroBox();
                Strategy = string.Empty;
                LayoutCategory = string.Empty;
                GeometrySource = string.Empty;
                Message = string.Empty;
            }
        }

        private class SingleMacroUsableArea
        {
            public double MinX { get; set; }
            public double MinY { get; set; }
            public double MaxX { get; set; }
            public double MaxY { get; set; }
            public double Width { get { return MaxX - MinX; } }
            public double Height { get { return MaxY - MinY; } }
            public double CenterX { get { return (MinX + MaxX) / 2.0; } }
            public double CenterY { get { return (MinY + MaxY) / 2.0; } }
            public string Source { get; set; }
        }

        private class SingleMacroBox
        {
            public double MinX { get; set; }
            public double MinY { get; set; }
            public double MaxX { get; set; }
            public double MaxY { get; set; }
            public double Width { get { return MaxX - MinX; } }
            public double Height { get { return MaxY - MinY; } }
        }

        private class BridgeRequest
        {
            public string RequestId { get; set; }
            public string Action { get; set; }
            public object Payload { get; set; }
        }

        private class BridgeResponse
        {
            public string RequestId { get; set; }
            public string Action { get; set; }
            public bool Success { get; set; }
            public object Payload { get; set; }
            public string Error { get; set; }

            public static BridgeResponse Ok(string requestId, string action, object payload)
            {
                return new BridgeResponse { RequestId = requestId, Action = action, Success = true, Payload = payload };
            }

            public static BridgeResponse Fail(string requestId, string action, string error)
            {
                return new BridgeResponse { RequestId = requestId, Action = action, Success = false, Error = error };
            }
        }

        private class ProjectDto
        {
            public string Name { get; set; }
            public decimal CommandVoltage { get; set; }
            public decimal PowerVoltage { get; set; }
        }

        private class MacroGeometryDto
        {
            public int MacroId { get; set; }
            public string MacroName { get; set; }
            public int Quantity { get; set; }
        }

        private class MacroVariablesDto
        {
            public List<MacroVariableAssignment> MacroVariables { get; set; }
        }

        private class SymbolPreviewDiagnosticDto
        {
            public string SymbolCode { get; set; }
            public string symbolCode { get; set; }
            public string TechnicalCode { get; set; }
            public string technicalCode { get; set; }
        }

        private class RuntimePreviewPaths
        {
            public string ApplicationDataFolder { get; set; }
            public string SelectedDwgPath { get; set; }
            public string SelectedOdaPath { get; set; }
            public List<string> TestedBlockPaths { get; set; }
            public List<string> TestedOdaPaths { get; set; }

            public RuntimePreviewPaths()
            {
                ApplicationDataFolder = string.Empty;
                SelectedDwgPath = string.Empty;
                SelectedOdaPath = string.Empty;
                TestedBlockPaths = new List<string>();
                TestedOdaPaths = new List<string>();
            }
        }

        private class IdDto
        {
            public string Id { get; set; }
        }

        private class DuplicateDto
        {
            public string Id { get; set; }
            public int Copies { get; set; }
            public string NewIdentification { get; set; }
            public int PositionXIncrement { get; set; }
            public int PositionYIncrement { get; set; }
        }

        private class MacroSelectionDto
        {
            public int Quantity { get; set; }
        }

        private class MacroSelection
        {
            public List<int> MacroIds { get; set; } = new List<int>();
            public string DisplayName { get; set; }
            public string Description { get; set; }
            public int FileType { get; set; }
            public string MacroTypeName { get; set; }
        }

        private class CircuitDto
        {
            public string Id { get; set; }
            public string MacroName { get; set; }
            public int MacroId { get; set; }
            public string MacroType { get; set; }
            public string CircuitIdentification { get; set; }
            public decimal LoadPower { get; set; }
            public string PowerUnit { get; set; }
            public decimal Voltage { get; set; }
            public string PhaseMode { get; set; }
            public decimal PowerFactor { get; set; }
            public string Manufacturer { get; set; }
            public string ManufacturerPartReference { get; set; }
            public string ComponentLibraryPath { get; set; }
            public string CircuitDescription { get; set; }
            public int PositionX { get; set; }
            public int PositionY { get; set; }
            public string PositionMode { get; set; }
            public string PageMode { get; set; }
            public int PageMark { get; set; }
            public string PageTag { get; set; }
            public int PageFileType { get; set; }
            public string PageDescription { get; set; }
            public int BookMark { get; set; }
            public string BookDescription { get; set; }
            public int Quantity { get; set; }
            public string PartialFitDecision { get; set; }
            public string OverflowHandlingMode { get; set; }
            public List<SelectedPlacementPlanItem> SelectedPlacementPlan { get; set; }
            public string SelectedPlacementPlanVersion { get; set; }
            public string SelectedPlacementPlanGeneratedAt { get; set; }
            public string PlacementSource { get; set; }
            public double SqlPlacementOffsetX { get; set; }
            public double SqlPlacementOffsetY { get; set; }
            public string SqlQuantityOverflowMode { get; set; }
            public int SqlQuantityOverflowTargetPageMark { get; set; }
            public string SqlQuantityOverflowTargetPageTag { get; set; }
            public string SqlQuantityOverflowTargetPageDescription { get; set; }
            public string SqlPlacementDiagnosticJson { get; set; }
            public bool AllowSqlPlacementFallback { get; set; }
            public int ProjectId { get; set; }
            public int PageFileId { get; set; }
            public string PageDwgPath { get; set; }
            public List<MacroVariableAssignment> MacroVariables { get; set; }
        }
    }
}
