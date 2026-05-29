using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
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
                CircuitConfiguration circuit = ToCircuit(dto, project, null);
                SingleMacroPlacementPlan placement = ApplyAutomaticPositionIfNeeded(store.ListCircuits(), circuit, dto);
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
                CircuitConfiguration template = ToCircuit(dto, project, null);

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
                CircuitConfiguration updated = ToCircuit(dto, project, current.Id);
                List<CircuitConfiguration> existing = store.ListCircuits()
                    .Where(c => c.Id != current.Id)
                    .ToList();
                SingleMacroPlacementPlan placement = ApplyAutomaticPositionIfNeeded(existing, updated, dto);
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
                            PageDescription = "Auto"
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
                    tag = string.IsNullOrWhiteSpace(p.Tag) ? FormatPageTag(p.Mark) : p.Tag,
                    description = p.Description,
                    fileType = p.FileType,
                    fileTypeName = GetFileTypeName(p.FileType),
                    label = string.IsNullOrWhiteSpace(p.Description)
                        ? (string.IsNullOrWhiteSpace(p.Tag) ? FormatPageTag(p.Mark) : p.Tag)
                        : p.Description + " (" + (string.IsNullOrWhiteSpace(p.Tag) ? FormatPageTag(p.Mark) : p.Tag) + ")"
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

        private object AnalyzeMacroVariables(object payload)
        {
            MacroGeometryDto dto = ConvertPayload<MacroGeometryDto>(payload);
            MacroVariableAnalysisResult result = new MacroVariableAnalyzer().Analyze(dto.MacroId, dto.MacroName);
            return new
            {
                success = result.Success,
                structuredEwgAnalysisAvailable = result.StructuredEwgAnalysisAvailable,
                macroFile = result.MacroFile,
                drawingFile = result.DrawingFile,
                variables = result.Variables,
                warnings = result.Warnings,
                logs = result.Logs
            };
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

            string logFile = Path.ChangeExtension(excelFilePath, ".log");
            SolidWorksElectricalAutomationService automationService = new SolidWorksElectricalAutomationService(application);
            EwErrorCode result = automationService.RunExcelAutomation(excelFilePath, logFile);

            return new
            {
                result = result.ToString(),
                logFile = logFile,
                success = result == EwErrorCode.EW_NO_ERROR
            };
        }

        private object PreviewExcelAutomation()
        {
            EnsureStore();
            string debugFilePath = Path.Combine(Path.GetDirectoryName(excelFilePath), "debug-preview.xlsx");

            using (ExcelConfigurationStore store = new ExcelConfigurationStore(excelFilePath))
            {
                ExcelAutomationPreview preview = store.BuildPreview();
                store.SaveDebugCopy(debugFilePath);

                return new
                {
                    excelFilePath = excelFilePath,
                    debugFilePath = debugFilePath,
                    sheet1 = preview.Sheet1Rows,
                    sheet2 = preview.Sheet2Rows
                };
            }
        }

        private void ResolvePageSelection(CircuitDto dto)
        {
            dto.PageFileType = NormalizeFileType(dto.PageFileType);

            if (string.Equals(dto.PageMode, "new", StringComparison.OrdinalIgnoreCase))
            {
                int macroDatabaseFileType;
                string macroFileTypeSource;
                MacroFileTypeResolver macroFileTypeResolver = new MacroFileTypeResolver();
                if (macroFileTypeResolver.TryResolveByMacroId(dto.MacroId, out macroDatabaseFileType, out macroFileTypeSource))
                {
                    dto.PageFileType = NormalizeFileType(macroDatabaseFileType);
                }

                if (dto.PageMark <= 0)
                {
                    dto.PageMark = GetNextPageMark(dto.PageFileType);
                }

                dto.PageTag = FormatPageTag(dto.PageMark);

                if (string.IsNullOrWhiteSpace(dto.PageDescription))
                {
                    throw new InvalidOperationException("Page description is required when inserting into a new page.");
                }

                dto.PageDescription = dto.PageDescription.Trim();

                return;
            }

            List<ProjectPageInfo> pages = GetProjectPageInfos();
            ProjectPageInfo selected = null;

            if (!string.IsNullOrWhiteSpace(dto.PageTag))
            {
                string requestedTag = dto.PageTag.Trim();
                selected = pages.FirstOrDefault(p => string.Equals(p.Tag, requestedTag, StringComparison.OrdinalIgnoreCase));
            }

            if (selected == null && dto.PageMark > 0)
            {
                selected = pages.FirstOrDefault(p => p.Mark == dto.PageMark && p.FileType == dto.PageFileType)
                    ?? pages.FirstOrDefault(p => p.Mark == dto.PageMark);
            }

            if (selected == null)
            {
                throw new InvalidOperationException("Select a valid project page.");
            }

            dto.PageMark = selected.Mark;
            dto.PageTag = string.IsNullOrWhiteSpace(selected.Tag) ? FormatPageTag(selected.Mark) : selected.Tag;
            dto.PageFileType = NormalizeFileType(selected.FileType);

            if (string.IsNullOrWhiteSpace(dto.PageDescription))
            {
                dto.PageDescription = selected.Description;
            }
        }

        private static string FormatPageTag(int mark)
        {
            if (mark <= 0)
            {
                return string.Empty;
            }

            return mark.ToString("00", CultureInfo.InvariantCulture);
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
                .GroupBy(p => new { p.Tag, p.Mark, p.FileType })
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
            if (errorCode != EwErrorCode.EW_NO_ERROR)
            {
                tag = string.Empty;
            }

            int mark = file.getTagNumber(out errorCode);
            if ((errorCode != EwErrorCode.EW_NO_ERROR || mark <= 0) && !string.IsNullOrWhiteSpace(tag))
            {
                int.TryParse(tag.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out mark);
            }

            if (string.IsNullOrWhiteSpace(tag))
            {
                tag = FormatPageTag(mark);
            }

            int fileType = (int)file.getFileType();
            result.Add(new ProjectPageInfo
            {
                Mark = mark,
                Tag = tag,
                FileType = NormalizeFileType(fileType),
                Description = SafeGetFileDescription(file)
            });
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
                        power = c.LoadPower
                    }).ToList()
                })
                .ToList();
        }

        private object BuildSummary(ProjectConfiguration project, List<CircuitConfiguration> circuits)
        {
            int pending = circuits.Count(c => string.IsNullOrWhiteSpace(c.MacroName) || string.IsNullOrWhiteSpace(c.CircuitIdentification));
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
                MacroVariables = CloneMacroVariables(dto.MacroVariables)
            };

            ApplyManufacturerSuggestion(circuit);

            return circuit;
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
                    Line = v.Line,
                    IsSavedOnly = v.IsSavedOnly,
                    Warning = Safe(v.Warning)
                })
                .ToList();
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
            public List<MacroVariableAssignment> MacroVariables { get; set; }
        }
    }
}
