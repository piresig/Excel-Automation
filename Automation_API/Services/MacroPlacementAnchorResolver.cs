using Automation_API.Domain;
using System;

namespace Automation_API.Services
{
    public static class MacroPlacementAnchorResolver
    {
        public static MacroPlacementAnchor Resolve(MacroGeometryResult geometryResult, int macroId, string macroName)
        {
            int resolvedMacroId = macroId;
            string resolvedMacroName = Safe(macroName);
            if (geometryResult != null && geometryResult.Geometry != null)
            {
                if (resolvedMacroId <= 0)
                {
                    resolvedMacroId = geometryResult.Geometry.MacroId;
                }

                if (string.IsNullOrWhiteSpace(resolvedMacroName))
                {
                    resolvedMacroName = Safe(geometryResult.Geometry.MacroName);
                }
            }

            double width = ResolveWidth(geometryResult);
            if (resolvedMacroId == 54 || Contains(resolvedMacroName, "Partida Direta"))
            {
                return CreateMacroInsertionPointIsRAnchor(
                    resolvedMacroId,
                    resolvedMacroName,
                    "hardcoded:MacroId=54:Partida Direta:insertion-point-is-r");
            }

            return new MacroPlacementAnchor
            {
                MacroId = resolvedMacroId,
                MacroName = resolvedMacroName,
                AnchorName = "LegacyPageAnchor",
                AnchorXRelativeToExportPosition = 0,
                AnchorYRelativeToExportPosition = 0,
                MacroRRelativeX = 0,
                MacroRRelativeY = 0,
                MacroSRelativeX = 0,
                MacroSRelativeY = 0,
                MacroTRelativeX = 0,
                MacroTRelativeY = 0,
                HasMacroRstInputEndpoints = false,
                ExportInsertionPointIsR = false,
                ProjectRLayoutOffsetX = 0,
                DefaultOffsetX = 0,
                DefaultOffsetY = 0,
                SqlBusQuantitySpacingX = 0,
                SqlBusQuantitySpacingSource = string.Empty,
                Source = "legacy-no-calibrated-macro-anchor",
                Diagnostic = "No calibrated macro anchor was found; SQL placement keeps the legacy export-position anchor."
            };
        }

        public static MacroPlacementAnchor CreateMacroRInputEndpointAnchor(int macroId, string macroName, string source)
        {
            return new MacroPlacementAnchor
            {
                MacroId = macroId,
                MacroName = Safe(macroName),
                AnchorName = "MacroRInputEndpointAnchor",
                AnchorXRelativeToExportPosition = 3,
                AnchorYRelativeToExportPosition = -24,
                MacroRRelativeX = 3,
                MacroRRelativeY = -24,
                MacroSRelativeX = 8,
                MacroSRelativeY = -29,
                MacroTRelativeX = 13,
                MacroTRelativeY = -34,
                HasMacroRstInputEndpoints = true,
                DefaultOffsetX = 0,
                DefaultOffsetY = 0,
                SqlBusQuantitySpacingX = 0,
                SqlBusQuantitySpacingSource = string.Empty,
                Source = Safe(source),
                Diagnostic = "Partida Direta uses R as the master connection point. R/S/T relative endpoints were calibrated from SWE visual import: R=(203,258), S=(208,253), T=(213,248) against exported position X=200,Y=282."
            };
        }

        public static MacroPlacementAnchor CreateMacroInsertionPointIsRAnchor(int macroId, string macroName, string source)
        {
            return new MacroPlacementAnchor
            {
                MacroId = macroId,
                MacroName = Safe(macroName),
                AnchorName = "MacroInsertionPointIsR",
                AnchorXRelativeToExportPosition = 0,
                AnchorYRelativeToExportPosition = 0,
                MacroRRelativeX = 0,
                MacroRRelativeY = 0,
                MacroSRelativeX = 5,
                MacroSRelativeY = -5,
                MacroTRelativeX = 10,
                MacroTRelativeY = -10,
                HasMacroRstInputEndpoints = true,
                ExportInsertionPointIsR = true,
                ProjectRLayoutOffsetX = 3,
                DefaultOffsetX = 0,
                DefaultOffsetY = 0,
                SqlBusQuantitySpacingX = 40,
                SqlBusQuantitySpacingSource = "macro-specific:Partida Direta:visual-clearance-minimum",
                Source = Safe(source),
                Diagnostic = "The macro export insertion point is the R input endpoint; no internal R anchor compensation is applied."
            };
        }

        public static MacroPlacementAnchor CreateTopCenterAnchor(int macroId, string macroName, double width, string source)
        {
            return CreateTopCenterAnchor(macroId, macroName, width, source, 0, 0);
        }

        public static MacroPlacementAnchor CreateTopCenterAnchor(int macroId, string macroName, double width, string source, double defaultOffsetX, double defaultOffsetY)
        {
            return new MacroPlacementAnchor
            {
                MacroId = macroId,
                MacroName = Safe(macroName),
                AnchorName = "MacroTopCenterAnchor",
                AnchorXRelativeToExportPosition = width / 2.0,
                AnchorYRelativeToExportPosition = 0,
                MacroRRelativeX = width / 2.0,
                MacroRRelativeY = 0,
                HasMacroRstInputEndpoints = false,
                ExportInsertionPointIsR = false,
                ProjectRLayoutOffsetX = 0,
                DefaultOffsetX = defaultOffsetX,
                DefaultOffsetY = defaultOffsetY,
                SqlBusQuantitySpacingX = 0,
                SqlBusQuantitySpacingSource = string.Empty,
                Source = Safe(source),
                Diagnostic = "#mac_posx/#mac_posy is the export position used by placementHint; the target anchor is the top center of the predicted macro box. Default macro offsets are applied before manual SQL offsets."
            };
        }

        public static MacroPlacementAnchor CreateInsertionBaseTopCenterAnchor(int macroId, string macroName, BoundingBoxInfo box, InsertionBaseInfo insertionBase, string source)
        {
            double centerX = box == null ? 0 : (box.MinX + box.MaxX) / 2.0;
            double topY = box == null ? 0 : box.MaxY;
            double baseX = insertionBase == null ? 0 : insertionBase.X;
            double baseY = insertionBase == null ? 0 : insertionBase.Y;
            return new MacroPlacementAnchor
            {
                MacroId = macroId,
                MacroName = Safe(macroName),
                AnchorName = "InsertionBaseTopCenterAnchor",
                AnchorXRelativeToExportPosition = centerX - baseX,
                AnchorYRelativeToExportPosition = topY - baseY,
                MacroRRelativeX = centerX - baseX,
                MacroRRelativeY = topY - baseY,
                HasMacroRstInputEndpoints = false,
                ExportInsertionPointIsR = false,
                ProjectRLayoutOffsetX = 0,
                DefaultOffsetX = 0,
                DefaultOffsetY = 0,
                SqlBusQuantitySpacingX = 0,
                SqlBusQuantitySpacingSource = string.Empty,
                Source = Safe(source),
                Diagnostic = "Diagnostic conversion for systems where the exported position is the raw insertion base."
            };
        }

        private static double ResolveWidth(MacroGeometryResult geometryResult)
        {
            if (geometryResult == null)
            {
                return 0;
            }

            if (geometryResult.BoundingBox != null && geometryResult.BoundingBox.IsKnown && geometryResult.BoundingBox.Width > 0)
            {
                return geometryResult.BoundingBox.Width;
            }

            if (geometryResult.Geometry != null && geometryResult.Geometry.Width > 0)
            {
                return geometryResult.Geometry.Width;
            }

            return 0;
        }

        private static bool Contains(string value, string expected)
        {
            return Safe(value).IndexOf(expected, StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static string Safe(string value)
        {
            return string.IsNullOrWhiteSpace(value) ? string.Empty : value.Trim();
        }
    }
}
