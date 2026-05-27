using Automation_API.Domain;
using ClosedXML.Excel;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Security.Cryptography;
using System.Text;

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
                LayoutCategory = source.LayoutCategory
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
                "PageMode"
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
                PageMode = sheet.Cell(row, 31).GetString()
            };
        }

        private static bool RowHasCircuitData(IXLWorksheet sheet, int row)
        {
            for (int column = 2; column <= 31; column++)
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
        }

        private void ExportAutomationSheets()
        {
            IXLWorksheet sheet1 = workbook.Worksheet(1);
            IXLWorksheet sheet2 = workbook.Worksheet(2);
            List<CircuitConfiguration> circuits = ListCircuits();

            ClearAutomationData(sheet1);
            ClearAutomationData(sheet2);

            int row = 6;
            foreach (CircuitConfiguration circuit in circuits)
            {
                sheet1.Cell(row, 1).Value = circuit.MacroName;
                sheet1.Cell(row, 2).Value = circuit.PositionX;
                sheet1.Cell(row, 3).Value = circuit.PositionY;
                sheet1.Cell(row, 4).Value = circuit.PageMark;
                sheet1.Cell(row, 5).Value = circuit.PageFileType;
                sheet1.Cell(row, 6).Value = circuit.PageDescription;
                sheet1.Cell(row, 7).Value = circuit.BookMark;
                sheet1.Cell(row, 8).Value = string.Equals(circuit.PageMode, "new", StringComparison.OrdinalIgnoreCase)
                    ? circuit.PageDescription
                    : circuit.BookDescription;

                sheet2.Cell(row, 1).Value = circuit.MacroName;
                sheet2.Cell(row, 2).Value = circuit.CircuitDescription;
                sheet2.Cell(row, 3).Value = circuit.CircuitIdentification;

                row++;
            }
        }

        private static void ClearAutomationData(IXLWorksheet sheet)
        {
            int lastRow = sheet.LastRowUsed()?.RowNumber() ?? 5;
            if (lastRow < 6)
            {
                return;
            }

            sheet.Range(6, 1, lastRow, Math.Max(sheet.LastColumnUsed()?.ColumnNumber() ?? 1, 22)).Clear(XLClearOptions.Contents);
        }

        private static List<ExcelAutomationPreviewRow> ReadPreviewRows(IXLWorksheet sheet, int maxColumns)
        {
            List<ExcelAutomationPreviewRow> rows = new List<ExcelAutomationPreviewRow>();
            int lastRow = sheet.LastRowUsed()?.RowNumber() ?? 5;

            for (int row = 6; row <= lastRow; row++)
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
            for (int column = 2; column <= 31; column++)
            {
                raw += sheet.Cell(row, column).GetString() + "|";
            }

            using (MD5 md5 = MD5.Create())
            {
                return new Guid(md5.ComputeHash(Encoding.UTF8.GetBytes(raw)));
            }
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
