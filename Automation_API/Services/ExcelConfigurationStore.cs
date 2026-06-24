using Automation_API.Domain;
using ClosedXML.Excel;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Web.Script.Serialization;

namespace Automation_API.Services
{
    public class ExcelConfigurationStore : IDisposable
    {
        private const string ConfigSheetName = "EXA_Config";
        private const string CircuitsSheetName = "EXA_Circuits";
        private readonly XLWorkbook workbook;
        private readonly string filePath;

        public ExcelConfigurationStore(string filePath)
        {
            this.filePath = filePath;
            workbook = new XLWorkbook(filePath);
            EnsureMetadataSheets();
        }

        public ProjectConfiguration LoadProjectConfiguration()
        {
            IXLWorksheet sheet = workbook.Worksheet(ConfigSheetName);
            return new ProjectConfiguration
            {
                Name = GetString(sheet.Cell(2, 1), "Padrao"),
                CommandVoltage = GetDecimal(sheet.Cell(2, 2)),
                PowerVoltage = GetDecimal(sheet.Cell(2, 3)),
                UpdatedAt = GetDateTime(sheet.Cell(2, 4))
            };
        }

        public void SaveProjectConfiguration(ProjectConfiguration configuration)
        {
            if (configuration == null)
            {
                throw new ArgumentNullException("configuration");
            }

            IXLWorksheet sheet = workbook.Worksheet(ConfigSheetName);
            sheet.Cell(2, 1).Value = configuration.Name;
            sheet.Cell(2, 2).Value = configuration.CommandVoltage;
            sheet.Cell(2, 3).Value = configuration.PowerVoltage;
            sheet.Cell(2, 4).Value = DateTime.Now;
        }

        public List<CircuitConfiguration> ListCircuits()
        {
            IXLWorksheet sheet = workbook.Worksheet(CircuitsSheetName);
            int lastRow = Math.Max(sheet.LastRowUsed()?.RowNumber() ?? 1, 1);
            List<CircuitConfiguration> circuits = new List<CircuitConfiguration>();

            for (int row = 2; row <= lastRow; row++)
            {
                string idValue = sheet.Cell(row, 1).GetString();
                if (string.IsNullOrWhiteSpace(idValue) && !RowHasCircuitData(sheet, row))
                {
                    continue;
                }

                circuits.Add(ReadCircuit(sheet, row));
            }

            return circuits;
        }

        public void AddCircuit(CircuitConfiguration circuit)
        {
            if (circuit == null)
            {
                throw new ArgumentNullException("circuit");
            }

            IXLWorksheet sheet = workbook.Worksheet(CircuitsSheetName);
            int nextRow = Math.Max(sheet.LastRowUsed()?.RowNumber() ?? 1, 1) + 1;
            WriteCircuit(sheet, nextRow, circuit);
        }

        public void UpdateCircuit(CircuitConfiguration circuit)
        {
            if (circuit == null)
            {
                throw new ArgumentNullException("circuit");
            }

            IXLWorksheet sheet = workbook.Worksheet(CircuitsSheetName);
            int row = FindCircuitRow(sheet, circuit.Id);
            if (row == -1)
            {
                throw new InvalidOperationException("Circuito nao encontrado para edicao.");
            }

            WriteCircuit(sheet, row, circuit);
        }

        public void RemoveCircuit(Guid circuitId)
        {
            IXLWorksheet sheet = workbook.Worksheet(CircuitsSheetName);
            int row = FindCircuitRow(sheet, circuitId);
            if (row != -1)
            {
                sheet.Row(row).Delete();
            }
        }

        public int MarkPendingCircuitsAsImported()
        {
            IXLWorksheet sheet = workbook.Worksheet(CircuitsSheetName);
            int lastRow = Math.Max(sheet.LastRowUsed()?.RowNumber() ?? 1, 1);
            int count = 0;

            for (int row = 2; row <= lastRow; row++)
            {
                if (!RowHasCircuitData(sheet, row))
                {
                    continue;
                }

                string status = NormalizeImportStatus(sheet.Cell(row, 32).GetString());
                if (IsPendingImportStatus(status))
                {
                    sheet.Cell(row, 32).Value = "Imported";
                    count++;
                }
            }

            return count;
        }

        public CircuitConfiguration DuplicateCircuit(Guid circuitId, string newIdentification, int positionXIncrement, int positionYIncrement)
        {
            CircuitConfiguration source = ListCircuits().FirstOrDefault(c => c.Id == circuitId);
            if (source == null)
            {
                throw new InvalidOperationException("Circuito nao encontrado para duplicacao.");
            }

            CircuitConfiguration duplicated = new CircuitConfiguration
            {
                MacroName = source.MacroName,
                MacroId = source.MacroId,
                MacroType = source.MacroType,
                CircuitIdentification = newIdentification,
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
                PositionX = source.PositionX + positionXIncrement,
                PositionY = source.PositionY + positionYIncrement,
                PageMark = source.PageMark,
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
                PageTag = source.PageTag,
                Quantity = source.Quantity,
                OverflowHandlingMode = source.OverflowHandlingMode,
                SelectedPlacementPlan = CloneSelectedPlacementPlan(source.SelectedPlacementPlan),
                SelectedPlacementPlanVersion = source.SelectedPlacementPlanVersion,
                SelectedPlacementPlanGeneratedAt = source.SelectedPlacementPlanGeneratedAt,
                ImportStatus = "Pending",
                MacroVariables = CloneMacroVariables(source.MacroVariables)
            };

            AddCircuit(duplicated);
            return duplicated;
        }

        public void Save()
        {
            ExportAutomationSheets();
            workbook.SaveAs(filePath);
        }

        public ExcelAutomationPreview BuildPreview()
        {
            ExportAutomationSheets();

            return new ExcelAutomationPreview
            {
                Sheet1Rows = ReadPreviewRows(workbook.Worksheet(1), 18),
                Sheet2Rows = ReadPreviewRows(workbook.Worksheet(2), 3)
            };
        }

        public void SaveDebugCopy(string debugFilePath)
        {
            ExportAutomationSheets();
            workbook.SaveAs(debugFilePath);
        }

        public void Dispose()
        {
            workbook.Dispose();
        }

        private void EnsureMetadataSheets()
        {
            IXLWorksheet configSheet = workbook.Worksheets.FirstOrDefault(s => s.Name == ConfigSheetName)
                ?? workbook.AddWorksheet(ConfigSheetName);
            EnsureConfigHeader(configSheet);

            IXLWorksheet circuitsSheet = workbook.Worksheets.FirstOrDefault(s => s.Name == CircuitsSheetName)
                ?? workbook.AddWorksheet(CircuitsSheetName);
            EnsureCircuitHeader(circuitsSheet);
        }

        private static void EnsureConfigHeader(IXLWorksheet sheet)
        {
            sheet.Cell(1, 1).Value = "Nome";
            sheet.Cell(1, 2).Value = "TensaoComando";
            sheet.Cell(1, 3).Value = "TensaoPotencia";
            sheet.Cell(1, 4).Value = "AtualizadoEm";
        }

        private static void EnsureCircuitHeader(IXLWorksheet sheet)
        {
            string[] headers =
            {
                "Id",
                "MacroName",
                "MacroId",
                "MacroType",
                "CircuitIdentification",
                "LoadPower",
                "PowerUnit",
                "PhaseMode",
                "PowerFactor",
                "Voltage",
                "Current",
                "Manufacturer",
                "ManufacturerPartReference",
                "ComponentLibraryPath",
                "CircuitDescription",
                "PositionX",
                "PositionY",
                "PageMark",
                "PageDescription",
                "BookMark",
                "BookDescription",
                "PageFileType",
                "MacroWidth",
                "MacroHeight",
                "MacroMinX",
                "MacroMinY",
                "MacroMaxX",
                "MacroMaxY",
                "PlacementStrategy",
                "LayoutCategory",
                "PageMode",
                "ImportStatus",
                "PageTag",
                "MacroVariablesJson",
                "Quantity",
                "OverflowHandlingMode",
                "SelectedPlacementPlanJson",
                "SelectedPlacementPlanVersion",
                "SelectedPlacementPlanGeneratedAt",
                "PlacementSource",
                "SqlPlacementOffsetX",
                "SqlPlacementOffsetY",
                "SqlPlacementDiagnosticJson"
            };

            for (int column = 0; column < headers.Length; column++)
            {
                sheet.Cell(1, column + 1).Value = headers[column];
            }
        }

        private static CircuitConfiguration ReadCircuit(IXLWorksheet sheet, int row)
        {
            Guid id;
            if (!Guid.TryParse(sheet.Cell(row, 1).GetString(), out id))
            {
                id = CreateLegacyCircuitId(sheet, row);
            }

            return new CircuitConfiguration
            {
                Id = id,
                MacroName = sheet.Cell(row, 2).GetString(),
                MacroId = GetInt(sheet.Cell(row, 3)),
                MacroType = sheet.Cell(row, 4).GetString(),
                CircuitIdentification = sheet.Cell(row, 5).GetString(),
                LoadPower = GetDecimal(sheet.Cell(row, 6)),
                PowerUnit = GetString(sheet.Cell(row, 7), "kW"),
                PhaseMode = GetString(sheet.Cell(row, 8), "tri"),
                PowerFactor = GetDecimal(sheet.Cell(row, 9)),
                Voltage = GetDecimal(sheet.Cell(row, 10)),
                Current = GetDecimal(sheet.Cell(row, 11)),
                Manufacturer = sheet.Cell(row, 12).GetString(),
                ManufacturerPartReference = sheet.Cell(row, 13).GetString(),
                ComponentLibraryPath = sheet.Cell(row, 14).GetString(),
                CircuitDescription = sheet.Cell(row, 15).GetString(),
                PositionX = GetInt(sheet.Cell(row, 16)),
                PositionY = GetInt(sheet.Cell(row, 17)),
                PageMark = GetInt(sheet.Cell(row, 18)),
                PageDescription = sheet.Cell(row, 19).GetString(),
                BookMark = GetInt(sheet.Cell(row, 20)),
                BookDescription = sheet.Cell(row, 21).GetString(),
                PageFileType = GetInt(sheet.Cell(row, 22)),
                MacroWidth = GetDouble(sheet.Cell(row, 23)),
                MacroHeight = GetDouble(sheet.Cell(row, 24)),
                MacroMinX = GetDouble(sheet.Cell(row, 25)),
                MacroMinY = GetDouble(sheet.Cell(row, 26)),
                MacroMaxX = GetDouble(sheet.Cell(row, 27)),
                MacroMaxY = GetDouble(sheet.Cell(row, 28)),
                PlacementStrategy = sheet.Cell(row, 29).GetString(),
                LayoutCategory = sheet.Cell(row, 30).GetString(),
                PageMode = sheet.Cell(row, 31).GetString(),
                ImportStatus = GetImportStatus(sheet, row),
                PageTag = GetPageTag(sheet, row),
                Quantity = GetInt(sheet.Cell(row, 35)) <= 0 ? 1 : GetInt(sheet.Cell(row, 35)),
                OverflowHandlingMode = GetString(sheet.Cell(row, 36), "current"),
                SelectedPlacementPlan = DeserializeSelectedPlacementPlan(sheet.Cell(row, 37).GetString()),
                SelectedPlacementPlanVersion = sheet.Cell(row, 38).GetString(),
                SelectedPlacementPlanGeneratedAt = sheet.Cell(row, 39).GetString(),
                PlacementSource = sheet.Cell(row, 40).GetString(),
                SqlPlacementOffsetX = GetDouble(sheet.Cell(row, 41)),
                SqlPlacementOffsetY = GetDouble(sheet.Cell(row, 42)),
                SqlPlacementDiagnosticJson = sheet.Cell(row, 43).GetString(),
                MacroVariables = DeserializeMacroVariables(GetMacroVariablesJson(sheet, row))
            };
        }

        private static bool RowHasCircuitData(IXLWorksheet sheet, int row)
        {
            for (int column = 2; column <= 43; column++)
            {
                if (!string.IsNullOrWhiteSpace(sheet.Cell(row, column).GetString()))
                {
                    return true;
                }
            }

            return false;
        }

        private static void WriteCircuit(IXLWorksheet sheet, int row, CircuitConfiguration circuit)
        {
            sheet.Cell(row, 1).Value = circuit.Id.ToString();
            sheet.Cell(row, 2).Value = circuit.MacroName;
            sheet.Cell(row, 3).Value = circuit.MacroId;
            sheet.Cell(row, 4).Value = circuit.MacroType;
            sheet.Cell(row, 5).Value = circuit.CircuitIdentification;
            sheet.Cell(row, 6).Value = circuit.LoadPower;
            sheet.Cell(row, 7).Value = circuit.PowerUnit;
            sheet.Cell(row, 8).Value = circuit.PhaseMode;
            sheet.Cell(row, 9).Value = circuit.PowerFactor;
            sheet.Cell(row, 10).Value = circuit.Voltage;
            sheet.Cell(row, 11).Value = circuit.Current;
            sheet.Cell(row, 12).Value = circuit.Manufacturer;
            sheet.Cell(row, 13).Value = circuit.ManufacturerPartReference;
            sheet.Cell(row, 14).Value = circuit.ComponentLibraryPath;
            sheet.Cell(row, 15).Value = circuit.CircuitDescription;
            sheet.Cell(row, 16).Value = circuit.PositionX;
            sheet.Cell(row, 17).Value = circuit.PositionY;
            sheet.Cell(row, 18).Value = circuit.PageMark;
            sheet.Cell(row, 19).Value = circuit.PageDescription;
            sheet.Cell(row, 20).Value = circuit.BookMark;
            sheet.Cell(row, 21).Value = circuit.BookDescription;
            sheet.Cell(row, 22).Value = circuit.PageFileType;
            sheet.Cell(row, 23).Value = circuit.MacroWidth;
            sheet.Cell(row, 24).Value = circuit.MacroHeight;
            sheet.Cell(row, 25).Value = circuit.MacroMinX;
            sheet.Cell(row, 26).Value = circuit.MacroMinY;
            sheet.Cell(row, 27).Value = circuit.MacroMaxX;
            sheet.Cell(row, 28).Value = circuit.MacroMaxY;
            sheet.Cell(row, 29).Value = circuit.PlacementStrategy;
            sheet.Cell(row, 30).Value = circuit.LayoutCategory;
            sheet.Cell(row, 31).Value = circuit.PageMode;
            sheet.Cell(row, 32).Value = NormalizeImportStatus(circuit.ImportStatus);
            sheet.Cell(row, 33).Value = NormalizePageTag(circuit.PageTag, circuit.PageMark);
            sheet.Cell(row, 34).Value = SerializeMacroVariables(circuit.MacroVariables);
            sheet.Cell(row, 35).Value = circuit.Quantity <= 0 ? 1 : circuit.Quantity;
            sheet.Cell(row, 36).Value = string.IsNullOrWhiteSpace(circuit.OverflowHandlingMode) ? "current" : circuit.OverflowHandlingMode;
            sheet.Cell(row, 37).Value = SerializeSelectedPlacementPlan(circuit.SelectedPlacementPlan);
            sheet.Cell(row, 38).Value = circuit.SelectedPlacementPlanVersion;
            sheet.Cell(row, 39).Value = circuit.SelectedPlacementPlanGeneratedAt;
            sheet.Cell(row, 40).Value = circuit.PlacementSource;
            sheet.Cell(row, 41).Value = circuit.SqlPlacementOffsetX;
            sheet.Cell(row, 42).Value = circuit.SqlPlacementOffsetY;
            sheet.Cell(row, 43).Value = circuit.SqlPlacementDiagnosticJson;
        }

        private void ExportAutomationSheets()
        {
            IXLWorksheet sheet1 = workbook.Worksheet(1);
            IXLWorksheet sheet2 = workbook.Worksheet(2);
            List<CircuitConfiguration> circuits = ListCircuits()
                .Where(c => IsPendingImportStatus(c.ImportStatus))
                .ToList();

            int headerRow = FindAutomationHeaderRow(sheet1);
            Dictionary<string, int> headerMap = BuildHeaderMap(sheet1, headerRow);
            ClearAutomationData(sheet1, headerRow);
            ClearAutomationData(sheet2, 5);

            MacroFileTypeResolver macroFileTypeResolver = new MacroFileTypeResolver();
            int row = headerRow + 1;
            foreach (CircuitConfiguration circuit in circuits)
            {
                List<AutomationCircuitRow> rows = BuildAutomationRows(circuit);
                foreach (AutomationCircuitRow automationRow in rows)
                {
                    WriteAutomationCircuitRow(sheet1, sheet2, headerMap, headerRow, row, automationRow, macroFileTypeResolver);
                    row++;
                }

                if (rows.Count > 1)
                {
                    LogSelectedPlacementPlanExport(circuit, rows.Count);
                }
            }
        }

        private static List<AutomationCircuitRow> BuildAutomationRows(CircuitConfiguration circuit)
        {
            List<AutomationCircuitRow> rows = new List<AutomationCircuitRow>();
            if (circuit == null)
            {
                return rows;
            }

            if (string.Equals(circuit.PlacementStrategy, "sql-bus-alignment", StringComparison.OrdinalIgnoreCase))
            {
                List<SqlBusPlacementInstance> sqlInstances = ResolveSqlBusExportInstances(circuit);
                int total = sqlInstances.Count == 0 ? 1 : sqlInstances.Count;
                if (sqlInstances.Count == 0)
                {
                    sqlInstances.Add(new SqlBusPlacementInstance
                    {
                        Index = 1,
                        PositionX = circuit.PositionX,
                        PositionY = circuit.PositionY,
                        RoundedPositionX = RoundExportPosition(circuit.PositionX),
                        RoundedPositionY = RoundExportPosition(circuit.PositionY),
                        InsideRBusRange = true
                    });
                }

                foreach (SqlBusPlacementInstance instance in sqlInstances)
                {
                    int pageMark = instance.PageMark > 0 ? instance.PageMark : circuit.PageMark;
                    bool existingPage = instance.ExistingPage || (instance.PageIndex <= 1 && string.Equals(circuit.PageMode, "existing", StringComparison.OrdinalIgnoreCase));
                    string pageTag = string.IsNullOrWhiteSpace(instance.PageTag)
                        ? (pageMark <= 0 ? GetEffectivePageTag(circuit) : FormatPageTag(pageMark))
                        : instance.PageTag;
                    string pageDescription = string.IsNullOrWhiteSpace(instance.PageDescription)
                        ? (instance.PageIndex <= 1 ? circuit.PageDescription : BuildContinuationDescription(circuit.PageDescription, pageMark))
                        : instance.PageDescription;

                    rows.Add(new AutomationCircuitRow
                    {
                        Circuit = circuit,
                        PositionX = ResolveRoundedExportPosition(instance.RoundedPositionX, instance.PositionX),
                        PositionY = ResolveRoundedExportPosition(instance.RoundedPositionY, instance.PositionY),
                        PageMark = pageMark,
                        PageTag = pageTag,
                        PageDescription = pageDescription,
                        ExistingPage = existingPage,
                        CopyIndex = instance.Index <= 0 ? rows.Count + 1 : instance.Index,
                        TotalCopies = total
                    });
                }
                return rows;
            }

            int expectedQuantity = circuit.Quantity <= 0 ? 1 : circuit.Quantity;
            SelectedPlacementPlanValidationResult validation = new SelectedPlacementPlanValidator()
                .Validate(circuit.OverflowHandlingMode, circuit.SelectedPlacementPlan, expectedQuantity);
            if (validation.IsValid
                && SelectedPlacementPlanValidator.RequiresSelectedPlan(circuit.OverflowHandlingMode)
                && circuit.SelectedPlacementPlan != null
                && circuit.SelectedPlacementPlan.Count > 0)
            {
                List<SelectedPlacementPlanItem> items = circuit.SelectedPlacementPlan
                    .OrderBy(item => item.QuantityIndex > 0 ? item.QuantityIndex : item.Index)
                    .ToList();

                int firstPage = items[0].PageNumber > 0 ? items[0].PageNumber : items[0].PageId;
                for (int i = 0; i < items.Count; i++)
                {
                    SelectedPlacementPlanItem item = items[i];
                    int page = item.PageNumber > 0 ? item.PageNumber : item.PageId;
                    rows.Add(new AutomationCircuitRow
                    {
                        Circuit = circuit,
                        PositionX = item.X,
                        PositionY = item.Y,
                        PageMark = page <= 0 ? circuit.PageMark : page,
                        PageTag = page <= 0 ? GetEffectivePageTag(circuit) : FormatPageTag(page),
                        PageDescription = page == firstPage ? circuit.PageDescription : BuildContinuationDescription(circuit.PageDescription, page),
                        ExistingPage = page == firstPage && string.Equals(circuit.PageMode, "existing", StringComparison.OrdinalIgnoreCase),
                        CopyIndex = i + 1,
                        TotalCopies = items.Count
                    });
                }

                return rows;
            }

            rows.Add(new AutomationCircuitRow
            {
                Circuit = circuit,
                PositionX = circuit.PositionX,
                PositionY = circuit.PositionY,
                PageMark = circuit.PageMark,
                PageTag = GetEffectivePageTag(circuit),
                PageDescription = circuit.PageDescription,
                ExistingPage = string.Equals(circuit.PageMode, "existing", StringComparison.OrdinalIgnoreCase),
                CopyIndex = 1,
                TotalCopies = 1
            });
            return rows;
        }

        private static List<SqlBusPlacementInstance> ResolveSqlBusExportInstances(CircuitConfiguration circuit)
        {
            List<SqlBusPlacementInstance> result = new List<SqlBusPlacementInstance>();
            if (circuit == null)
            {
                return result;
            }

            SqlBusAlignmentResult diagnostic = DeserializeSqlBusDiagnostic(circuit.SqlPlacementDiagnosticJson);
            if (diagnostic != null && diagnostic.QuantityPlan != null && diagnostic.QuantityPlan.Count > 0)
            {
                return diagnostic.QuantityPlan
                    .Where(item => item != null)
                    .OrderBy(item => item.Index <= 0 ? int.MaxValue : item.Index)
                    .ToList();
            }

            int quantity = circuit.Quantity <= 0 ? 1 : circuit.Quantity;
            double spacingX = circuit.MacroWidth > 0 ? circuit.MacroWidth + 10.0 : 25.0;
            for (int i = 0; i < quantity; i++)
            {
                double x = circuit.PositionX + (i * spacingX);
                double y = circuit.PositionY;
                result.Add(new SqlBusPlacementInstance
                {
                    Index = i + 1,
                    PositionX = x,
                    PositionY = y,
                    RoundedPositionX = (int)Math.Round(x, MidpointRounding.AwayFromZero),
                    RoundedPositionY = (int)Math.Round(y, MidpointRounding.AwayFromZero),
                    InsideRBusRange = true
                });
            }

            return result;
        }

        private static int ResolveRoundedExportPosition(int roundedPosition, double rawPosition)
        {
            if (roundedPosition != 0 || Math.Abs(rawPosition) < 0.0001)
            {
                return roundedPosition;
            }

            return RoundExportPosition(rawPosition);
        }

        private static int RoundExportPosition(double value)
        {
            return (int)Math.Round(value, MidpointRounding.AwayFromZero);
        }

        private static SqlBusAlignmentResult DeserializeSqlBusDiagnostic(string json)
        {
            if (string.IsNullOrWhiteSpace(json) || !LooksLikeJson(json))
            {
                return null;
            }

            try
            {
                return new JavaScriptSerializer().Deserialize<SqlBusAlignmentResult>(json);
            }
            catch
            {
                return null;
            }
        }

        private static void WriteAutomationCircuitRow(IXLWorksheet sheet1, IXLWorksheet sheet2, Dictionary<string, int> headerMap, int headerRow, int row, AutomationCircuitRow automationRow, MacroFileTypeResolver macroFileTypeResolver)
        {
            CircuitConfiguration circuit = automationRow.Circuit;
            int pageFileType = NormalizeExcelFileType(circuit.PageFileType);

            if (!automationRow.ExistingPage)
            {
                int macroDatabaseFileType;
                string macroFileTypeSource;
                if (macroFileTypeResolver.TryResolveByMacroId(circuit.MacroId, out macroDatabaseFileType, out macroFileTypeSource))
                {
                    pageFileType = NormalizeExcelFileType(macroDatabaseFileType);
                }
            }

            WriteAutomationValue(sheet1, headerMap, row, "#mac_name", circuit.MacroName);
            WriteAutomationValue(sheet1, headerMap, row, "#mac_posx", automationRow.PositionX);
            WriteAutomationValue(sheet1, headerMap, row, "#mac_posy", automationRow.PositionY);
            WriteAutomationValue(sheet1, headerMap, row, "#fil_title", automationRow.PageTag);

            if (automationRow.ExistingPage)
            {
                WriteAutomationValue(sheet1, headerMap, row, "#fil_filetype", string.Empty);
                WriteAutomationValue(sheet1, headerMap, row, "#fil.tra_0.l1", string.Empty);
                WriteAutomationValue(sheet1, headerMap, row, "#bun_tag", string.Empty);
                WriteAutomationValue(sheet1, headerMap, row, "#bun.tra_0.l1", string.Empty);
                WriteAutomationValue(sheet1, headerMap, row, "#fol_name", string.Empty);
                WriteAutomationValue(sheet1, headerMap, row, "#fol.tra_0.l1", string.Empty);
                WriteAutomationValue(sheet1, headerMap, row, "#loc_text", string.Empty);
                WriteAutomationValue(sheet1, headerMap, row, "#loc.tra_0.l1", string.Empty);
            }
            else
            {
                WriteAutomationValue(sheet1, headerMap, row, "#fil_filetype", pageFileType);
                WriteAutomationValue(sheet1, headerMap, row, "#fil.tra_0.l1", automationRow.PageDescription);
                WriteAutomationValue(sheet1, headerMap, row, "#bun_tag", circuit.BookMark <= 0 ? 1 : circuit.BookMark);
                WriteAutomationValue(sheet1, headerMap, row, "#bun.tra_0.l1", string.IsNullOrWhiteSpace(circuit.BookDescription) ? "Default" : circuit.BookDescription);
            }

            string suffix = automationRow.TotalCopies > 1 ? " " + automationRow.CopyIndex.ToString(CultureInfo.InvariantCulture) : string.Empty;
            WriteAutomationValue(sheet1, headerMap, row, "#fun_text", circuit.CircuitIdentification + suffix);
            WriteAutomationValue(sheet1, headerMap, row, "#fun.tra_0.l1", circuit.CircuitDescription);
            WriteMacroVariables(sheet1, headerRow, row, circuit.MacroVariables);

            sheet2.Cell(row, 1).Value = circuit.MacroName;
            sheet2.Cell(row, 2).Value = circuit.CircuitDescription;
            sheet2.Cell(row, 3).Value = circuit.CircuitIdentification + suffix;
        }

        private static int FindAutomationHeaderRow(IXLWorksheet sheet)
        {
            int lastRow = Math.Min(sheet.LastRowUsed()?.RowNumber() ?? 10, 50);
            int lastColumn = Math.Min(sheet.LastColumnUsed()?.ColumnNumber() ?? 30, 200);
            for (int row = 1; row <= lastRow; row++)
            {
                for (int column = 1; column <= lastColumn; column++)
                {
                    if (string.Equals(NormalizeToken(sheet.Cell(row, column).GetString()), "#mac_name", StringComparison.OrdinalIgnoreCase))
                    {
                        return row;
                    }
                }
            }

            return 5;
        }

        private static Dictionary<string, int> BuildHeaderMap(IXLWorksheet sheet, int headerRow)
        {
            Dictionary<string, int> map = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            int lastColumn = Math.Max(sheet.LastColumnUsed()?.ColumnNumber() ?? 1, 1);
            for (int column = 1; column <= lastColumn; column++)
            {
                string token = NormalizeToken(sheet.Cell(headerRow, column).GetString());
                if (!string.IsNullOrWhiteSpace(token) && token.StartsWith("#", StringComparison.Ordinal) && !map.ContainsKey(token))
                {
                    map[token] = column;
                }
            }

            return map;
        }

        private static string NormalizeToken(string value)
        {
            return string.IsNullOrWhiteSpace(value) ? string.Empty : value.Trim();
        }

        private static void WriteAutomationValue(IXLWorksheet sheet, Dictionary<string, int> headerMap, int row, string token, object value)
        {
            int column;
            if (!headerMap.TryGetValue(token, out column))
            {
                return;
            }

            string text = value == null ? string.Empty : Convert.ToString(value, CultureInfo.InvariantCulture);
            if (string.IsNullOrWhiteSpace(text))
            {
                sheet.Cell(row, column).Clear(XLClearOptions.Contents);
                return;
            }

            sheet.Cell(row, column).Value = text;
        }

        private static void WriteMacroVariables(IXLWorksheet sheet, int headerRow, int row, List<MacroVariableAssignment> variables)
        {
            List<Tuple<int, int>> pairs = FindVariablePairs(sheet, headerRow);
            if (pairs.Count == 0)
            {
                return;
            }

            List<MacroVariableAssignment> cleanVariables = (variables ?? new List<MacroVariableAssignment>())
                .Where(v => v != null && IsExportableVariable(v.Name))
                .GroupBy(v => v.Name, StringComparer.OrdinalIgnoreCase)
                .Select(g => g.First())
                .ToList();

            for (int i = 0; i < pairs.Count; i++)
            {
                sheet.Cell(row, pairs[i].Item1).Clear(XLClearOptions.Contents);
                sheet.Cell(row, pairs[i].Item2).Clear(XLClearOptions.Contents);
            }

            int count = Math.Min(cleanVariables.Count, pairs.Count);
            for (int i = 0; i < count; i++)
            {
                sheet.Cell(row, pairs[i].Item1).Value = cleanVariables[i].Name;
                sheet.Cell(row, pairs[i].Item2).Value = cleanVariables[i].Value ?? string.Empty;
            }
        }

        private static List<Tuple<int, int>> FindVariablePairs(IXLWorksheet sheet, int headerRow)
        {
            List<Tuple<int, int>> pairs = new List<Tuple<int, int>>();
            int lastColumn = Math.Max(sheet.LastColumnUsed()?.ColumnNumber() ?? 1, 1);
            for (int column = 1; column < lastColumn; column++)
            {
                string current = NormalizeToken(sheet.Cell(headerRow, column).GetString());
                string next = NormalizeToken(sheet.Cell(headerRow, column + 1).GetString());
                if (current.StartsWith("#mac_var_name", StringComparison.OrdinalIgnoreCase)
                    && next.StartsWith("#mac_var_value", StringComparison.OrdinalIgnoreCase))
                {
                    pairs.Add(Tuple.Create(column, column + 1));
                    column++;
                }
            }

            return pairs;
        }

        private static void ClearAutomationData(IXLWorksheet sheet, int headerRow)
        {
            int lastRow = sheet.LastRowUsed()?.RowNumber() ?? headerRow;
            if (lastRow <= headerRow)
            {
                return;
            }

            sheet.Range(headerRow + 1, 1, lastRow, Math.Max(sheet.LastColumnUsed()?.ColumnNumber() ?? 1, 22)).Clear(XLClearOptions.Contents);
        }

        private static List<ExcelAutomationPreviewRow> ReadPreviewRows(IXLWorksheet sheet, int maxColumns)
        {
            List<ExcelAutomationPreviewRow> rows = new List<ExcelAutomationPreviewRow>();
            int headerRow = FindAutomationHeaderRow(sheet);
            int lastRow = sheet.LastRowUsed()?.RowNumber() ?? headerRow;

            for (int row = headerRow + 1; row <= lastRow; row++)
            {
                bool hasValue = false;
                List<string> values = new List<string>();
                for (int column = 1; column <= maxColumns; column++)
                {
                    string value = sheet.Cell(row, column).GetString();
                    values.Add(value);
                    if (!string.IsNullOrWhiteSpace(value))
                    {
                        hasValue = true;
                    }
                }

                if (hasValue)
                {
                    rows.Add(new ExcelAutomationPreviewRow
                    {
                        RowNumber = row,
                        Values = values
                    });
                }
            }

            return rows;
        }

        private static int FindCircuitRow(IXLWorksheet sheet, Guid circuitId)
        {
            int lastRow = Math.Max(sheet.LastRowUsed()?.RowNumber() ?? 1, 1);
            for (int row = 2; row <= lastRow; row++)
            {
                if (string.Equals(sheet.Cell(row, 1).GetString(), circuitId.ToString(), StringComparison.OrdinalIgnoreCase))
                {
                    return row;
                }

                Guid parsed;
                if (!Guid.TryParse(sheet.Cell(row, 1).GetString(), out parsed)
                    && RowHasCircuitData(sheet, row)
                    && CreateLegacyCircuitId(sheet, row) == circuitId)
                {
                    return row;
                }
            }

            return -1;
        }

        private static Guid CreateLegacyCircuitId(IXLWorksheet sheet, int row)
        {
            string raw = "EXA-LEGACY|" + row.ToString(CultureInfo.InvariantCulture) + "|";
            for (int column = 2; column <= 43; column++)
            {
                raw += sheet.Cell(row, column).GetString() + "|";
            }

            using (MD5 md5 = MD5.Create())
            {
                return new Guid(md5.ComputeHash(Encoding.UTF8.GetBytes(raw)));
            }
        }

        public static bool IsPendingImportStatus(string status)
        {
            return string.Equals(NormalizeImportStatus(status), "Pending", StringComparison.OrdinalIgnoreCase);
        }

        public static string NormalizeImportStatus(string status)
        {
            if (string.Equals(status, "Imported", StringComparison.OrdinalIgnoreCase))
            {
                return "Imported";
            }

            if (string.Equals(status, "Skipped", StringComparison.OrdinalIgnoreCase))
            {
                return "Skipped";
            }

            if (string.Equals(status, "Error", StringComparison.OrdinalIgnoreCase))
            {
                return "Error";
            }

            return "Pending";
        }

        private static string GetImportStatus(IXLWorksheet sheet, int row)
        {
            string current = sheet.Cell(row, 32).GetString();
            return IsKnownImportStatus(current) ? NormalizeImportStatus(current) : "Pending";
        }

        private static string GetPageTag(IXLWorksheet sheet, int row)
        {
            string currentStatusOrLegacyTag = sheet.Cell(row, 32).GetString();
            string currentTag = sheet.Cell(row, 33).GetString();

            if (IsUsablePageTag(currentTag))
            {
                return currentTag.Trim();
            }

            if (IsUsablePageTag(currentStatusOrLegacyTag))
            {
                return currentStatusOrLegacyTag.Trim();
            }

            return FormatPageTag(GetInt(sheet.Cell(row, 18)));
        }

        private static string GetMacroVariablesJson(IXLWorksheet sheet, int row)
        {
            string current = sheet.Cell(row, 34).GetString();
            if (!string.IsNullOrWhiteSpace(current))
            {
                return current;
            }

            string legacy = sheet.Cell(row, 33).GetString();
            return LooksLikeJson(legacy) ? legacy : string.Empty;
        }

        private static bool IsKnownImportStatus(string status)
        {
            return string.Equals(status, "Pending", StringComparison.OrdinalIgnoreCase)
                || string.Equals(status, "Imported", StringComparison.OrdinalIgnoreCase)
                || string.Equals(status, "Skipped", StringComparison.OrdinalIgnoreCase)
                || string.Equals(status, "Error", StringComparison.OrdinalIgnoreCase);
        }

        private static bool LooksLikeJson(string value)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                return false;
            }

            string trimmed = value.TrimStart();
            return trimmed.StartsWith("[", StringComparison.Ordinal) || trimmed.StartsWith("{", StringComparison.Ordinal);
        }

        private static string GetEffectivePageTag(CircuitConfiguration circuit)
        {
            if (circuit == null)
            {
                return string.Empty;
            }

            return NormalizePageTag(circuit.PageTag, circuit.PageMark);
        }

        private static string NormalizePageTag(string pageTag, int pageMark)
        {
            if (IsUsablePageTag(pageTag))
            {
                return pageTag.Trim();
            }

            return FormatPageTag(pageMark);
        }

        private static bool IsUsablePageTag(string value)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                return false;
            }

            string text = value.Trim();
            if (text.Length > 32 || LooksLikeJson(text) || IsKnownImportStatus(text))
            {
                return false;
            }

            // Prevent corrupted PageTag values caused by legacy column shifts, for example
            // project/config timestamps such as 2026-06-01T09:02:25.
            if (text.Length >= 10
                && char.IsDigit(text[0])
                && char.IsDigit(text[1])
                && char.IsDigit(text[2])
                && char.IsDigit(text[3])
                && text[4] == '-'
                && char.IsDigit(text[5])
                && char.IsDigit(text[6])
                && text[7] == '-'
                && char.IsDigit(text[8])
                && char.IsDigit(text[9]))
            {
                return false;
            }

            foreach (char c in text)
            {
                if (!(char.IsLetterOrDigit(c) || c == '_' || c == '-' || c == '.'))
                {
                    return false;
                }
            }

            return true;
        }

        private static string FormatPageTag(int mark)
        {
            return mark <= 0 ? string.Empty : mark.ToString("00", CultureInfo.InvariantCulture);
        }

        private static string BuildContinuationDescription(string pageDescription, int pageMark)
        {
            string baseDescription = string.IsNullOrWhiteSpace(pageDescription) ? "Continuation" : pageDescription.Trim();
            string suffix = " continuation " + FormatPageTag(pageMark);
            if (baseDescription.IndexOf(suffix, StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return baseDescription;
            }

            return baseDescription + suffix;
        }

        private static int NormalizeExcelFileType(int fileType)
        {
            switch (fileType)
            {
                case 0:
                case 1:
                case 5:
                case 9:
                case 12:
                    return fileType;
                default:
                    return 0;
            }
        }

        private static string SerializeMacroVariables(List<MacroVariableAssignment> variables)
        {
            List<MacroVariableAssignment> clean = CloneMacroVariables(variables)
                .Where(v => IsExportableVariable(v.Name))
                .ToList();
            return clean.Count == 0 ? string.Empty : new JavaScriptSerializer().Serialize(clean);
        }

        private static string SerializeSelectedPlacementPlan(List<SelectedPlacementPlanItem> items)
        {
            List<SelectedPlacementPlanItem> clean = CloneSelectedPlacementPlan(items);
            return clean.Count == 0 ? string.Empty : new JavaScriptSerializer().Serialize(clean);
        }

        private static List<SelectedPlacementPlanItem> DeserializeSelectedPlacementPlan(string json)
        {
            if (string.IsNullOrWhiteSpace(json))
            {
                return new List<SelectedPlacementPlanItem>();
            }

            try
            {
                List<SelectedPlacementPlanItem> values = new JavaScriptSerializer().Deserialize<List<SelectedPlacementPlanItem>>(json);
                return CloneSelectedPlacementPlan(values);
            }
            catch
            {
                return new List<SelectedPlacementPlanItem>();
            }
        }

        private static List<MacroVariableAssignment> DeserializeMacroVariables(string json)
        {
            if (string.IsNullOrWhiteSpace(json))
            {
                return new List<MacroVariableAssignment>();
            }

            try
            {
                List<MacroVariableAssignment> values = new JavaScriptSerializer().Deserialize<List<MacroVariableAssignment>>(json);
                return CloneMacroVariables(values)
                    .Where(v => IsExportableVariable(v.Name))
                    .ToList();
            }
            catch
            {
                return new List<MacroVariableAssignment>();
            }
        }

        private static List<MacroVariableAssignment> CloneMacroVariables(List<MacroVariableAssignment> variables)
        {
            return (variables ?? new List<MacroVariableAssignment>())
                .Where(v => v != null)
                .Select(v => new MacroVariableAssignment
                {
                    Name = v.Name,
                    Value = v.Value,
                    Source = v.Source,
                    EntityType = v.EntityType,
                    Handle = v.Handle,
                    Layer = v.Layer,
                    ComponentTag = v.ComponentTag,
                    ComponentName = v.ComponentName,
                    PreviewPath = v.PreviewPath,
                    Line = v.Line,
                    IsSavedOnly = v.IsSavedOnly,
                    Warning = v.Warning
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

        private static void LogSelectedPlacementPlanExport(CircuitConfiguration circuit, int rowCount)
        {
            try
            {
                string folder = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "SKA",
                    "Automation_API");
                Directory.CreateDirectory(folder);
                string path = Path.Combine(folder, "selected-placement-plan.log");
                File.AppendAllText(path,
                    DateTime.Now.ToString("s", CultureInfo.InvariantCulture)
                    + " status=exported"
                    + " overflowHandlingMode=" + Safe(circuit == null ? string.Empty : circuit.OverflowHandlingMode)
                    + " rows=" + rowCount.ToString(CultureInfo.InvariantCulture)
                    + Environment.NewLine);
            }
            catch
            {
            }
        }

        private static bool IsExportableVariable(string name)
        {
            if (string.IsNullOrWhiteSpace(name)) return false;
            string variable = name.Trim();
            if (!variable.StartsWith("%", StringComparison.Ordinal) || !variable.EndsWith("%", StringComparison.Ordinal)) return false;
            if (variable.StartsWith("%%", StringComparison.Ordinal)) return false;
            if (variable.IndexOf("%<", StringComparison.Ordinal) >= 0 || variable.IndexOf(">%", StringComparison.Ordinal) >= 0) return false;
            if (string.Equals(variable, "%WHITESPACE%", StringComparison.OrdinalIgnoreCase)) return false;
            if (string.Equals(variable, "%%WHITESPACE%%", StringComparison.OrdinalIgnoreCase)) return false;
            return variable.Substring(1, variable.Length - 2).Any(char.IsLetterOrDigit);
        }

        private static string Safe(string value)
        {
            return string.IsNullOrWhiteSpace(value) ? string.Empty : value.Trim();
        }

        private class AutomationCircuitRow
        {
            public CircuitConfiguration Circuit { get; set; }
            public double PositionX { get; set; }
            public double PositionY { get; set; }
            public int PageMark { get; set; }
            public string PageTag { get; set; }
            public string PageDescription { get; set; }
            public bool ExistingPage { get; set; }
            public int CopyIndex { get; set; }
            public int TotalCopies { get; set; }
        }

        private static string GetString(IXLCell cell, string fallback)
        {
            string value = cell.GetString();
            return string.IsNullOrWhiteSpace(value) ? fallback : value;
        }

        private static decimal GetDecimal(IXLCell cell)
        {
            decimal value;
            if (decimal.TryParse(cell.GetString(), NumberStyles.Any, CultureInfo.CurrentCulture, out value))
            {
                return value;
            }

            if (decimal.TryParse(cell.GetString(), NumberStyles.Any, CultureInfo.InvariantCulture, out value))
            {
                return value;
            }

            return 0;
        }

        private static int GetInt(IXLCell cell)
        {
            int value;
            return int.TryParse(cell.GetString(), out value) ? value : 0;
        }

        private static double GetDouble(IXLCell cell)
        {
            double value;
            if (double.TryParse(cell.GetString(), NumberStyles.Any, CultureInfo.CurrentCulture, out value))
            {
                return value;
            }

            return double.TryParse(cell.GetString(), NumberStyles.Any, CultureInfo.InvariantCulture, out value) ? value : 0;
        }

        private static DateTime GetDateTime(IXLCell cell)
        {
            DateTime value;
            return DateTime.TryParse(cell.GetString(), out value) ? value : DateTime.MinValue;
        }
    }

    public class ExcelAutomationPreview
    {
        public List<ExcelAutomationPreviewRow> Sheet1Rows { get; set; }
        public List<ExcelAutomationPreviewRow> Sheet2Rows { get; set; }
    }

    public class ExcelAutomationPreviewRow
    {
        public int RowNumber { get; set; }
        public List<string> Values { get; set; }
    }
}
