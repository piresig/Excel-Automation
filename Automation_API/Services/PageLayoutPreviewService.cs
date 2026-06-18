using Automation_API.Domain;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace Automation_API.Services
{
    public class PageLayoutPreviewService
    {
        private const string PreviewVersion = "phase2-macro-svg-v1";
        private static readonly bool PageLayoutDebugMode = false;

        public PageLayoutPreviewResult Generate(PageLayoutPreviewRequest request)
        {
            Stopwatch stopwatch = Stopwatch.StartNew();
            PageLayoutPreviewResult result = new PageLayoutPreviewResult();
            request = Normalize(request);
            string odaPath = string.Empty;
            string titleBlockDxfPath = string.Empty;

            try
            {
                result.TitleBlockName = request.DefaultSchematicTitleBlock;
                result.TestedTitleBlockPaths = ResolveTitleBlockCandidates(request.ApplicationDataFolder, request.DefaultSchematicTitleBlock);
                result.TitleBlockPath = ResolveTitleBlockPath(result.TestedTitleBlockPaths);
                result.TitleBlockFound = !string.IsNullOrWhiteSpace(result.TitleBlockPath) && File.Exists(result.TitleBlockPath);
                result.YConvention = "SVG Y is inverted from CAD coordinates: svgY = pageMaxY + pageMinY - cadY. Item boxes use SmartPlacement predicted MinX/MinY/MaxX/MaxY.";

                PageLayoutPreviewArea pageBox = ResolvePageBox(request, result, out odaPath, out titleBlockDxfPath);
                result.PageWidth = pageBox.Width;
                result.PageHeight = pageBox.Height;
                result.RequestedQuantity = request.RequestedQuantity > 0 ? request.RequestedQuantity : request.Quantity;
                result.PlannedItemCount = request.PlannedItemCount > 0 ? request.PlannedItemCount : (request.Items == null ? 0 : request.Items.Count);
                result.SelectedPageItemCount = request.SelectedPageItemCount > 0 ? request.SelectedPageItemCount : result.PlannedItemCount;
                result.RemainingCount = Math.Max(0, request.RemainingCount);
                result.PageCount = request.PageCount > 0 ? request.PageCount : 1;
                result.OverflowHandlingMode = string.IsNullOrWhiteSpace(request.OverflowHandlingMode) ? "current" : request.OverflowHandlingMode;
                result.CurrentFitsCount = request.CurrentFitsCount;
                result.CurrentRemainingCount = request.CurrentRemainingCount;
                result.PreviewPlannedCount = request.PreviewPlannedCount;
                result.PreviewPageCount = request.PreviewPageCount;
                result.MinSpacingX = request.MinSpacingX;
                result.MinSpacingY = request.MinSpacingY;
                result.AdjustedSpacingX = request.AdjustedSpacingX;
                result.AdjustedSpacingY = request.AdjustedSpacingY;
                result.AdjustedGridRows = request.AdjustedGridRows;
                result.AdjustedGridColumns = request.AdjustedGridColumns;
                result.OverlapDetected = request.OverlapDetected;
                result.OutsideUsableAreaCount = request.OutsideUsableAreaCount;
                result.CouldFitAllOnCurrentPage = request.CouldFitAllOnCurrentPage;
                result.SplitPageCount = request.SplitPageCount;
                result.SelectedPlanItemCount = request.SelectedPlanItemCount > 0 ? request.SelectedPlanItemCount : request.PreviewPlannedCount;
                result.SelectedPageCount = request.SelectedPageCount > 0 ? request.SelectedPageCount : request.PreviewPageCount;
                result.SelectedPlacementPlanVersion = request.SelectedPlacementPlanVersion;
                result.SelectedPlacementPlanGeneratedAt = request.SelectedPlacementPlanGeneratedAt;
                result.FitMode = "full-page";
                result.SourceOfPlacementPlan = string.IsNullOrWhiteSpace(request.SourceOfPlacementPlan) ? "unknown" : request.SourceOfPlacementPlan;
                result.LayoutGeometrySource = string.IsNullOrWhiteSpace(request.SourceOfPlacementPlan) ? "SmartPlacementEngine/MacroGeometryService" : request.SourceOfPlacementPlan;
                result.LayoutWidth = request.MacroWidth;
                result.LayoutHeight = request.MacroHeight;
                result.FitsSource = "SmartPlacementEngine.Plan.Items";
                result.SmartPlacementFits = request.CurrentFitsCount;
                result.ActivePreviewPage = request.TargetPageId <= 0 ? 1 : request.TargetPageId;
                result.UsableArea = new PageLayoutPreviewArea
                {
                    MinX = request.UsableMinX,
                    MinY = request.UsableMinY,
                    MaxX = request.UsableMaxX,
                    MaxY = request.UsableMaxY,
                    Source = "configuration/smart-placement"
                };

                result.Items = BuildItems(request, result.UsableArea);
                MacroSvgPreviewResult macroPreview = TryGenerateMacroPreview(request, result);
                result.MacroPreviewSuccess = macroPreview != null && macroPreview.Success;
                result.MacroPreviewMode = result.MacroPreviewSuccess ? "real-svg" : "bounding-box";
                result.RenderGeometrySource = result.MacroPreviewSuccess && macroPreview.BoundingBox != null
                    ? macroPreview.BoundingBox.Source
                    : "none";
                result.RenderWidth = result.MacroPreviewSuccess ? macroPreview.Width : 0;
                result.RenderHeight = result.MacroPreviewSuccess ? macroPreview.Height : 0;
                if (macroPreview != null)
                {
                    result.MacroPreviewWarnings.AddRange(macroPreview.Warnings);
                    if (!macroPreview.Success && !string.IsNullOrWhiteSpace(macroPreview.ErrorMessage))
                    {
                        result.MacroPreviewWarnings.Add(macroPreview.ErrorMessage);
                        result.Warnings.Add("Macro drawing preview unavailable; using bounding box.");
                    }
                }

                foreach (PageLayoutPreviewItem item in result.Items)
                {
                    item.DrawingMode = result.MacroPreviewSuccess ? "real-svg" : "bounding-box";
                }

                result.PlannedItemCount = result.Items.Count;
                if (result.SelectedPlanItemCount <= 0)
                {
                    result.SelectedPlanItemCount = result.Items.Count;
                }

                result.SelectedPageItemCount = result.Items.Count(i => i.PageNumber == (request.TargetPageId <= 0 ? 1 : request.TargetPageId));
                result.PreviewFits = result.SelectedPageItemCount;
                result.PageCount = Math.Max(result.PageCount, result.Items.Select(i => i.PageNumber <= 0 ? 1 : i.PageNumber).Distinct().Count());
                if (result.SelectedPageCount <= 0)
                {
                    result.SelectedPageCount = result.PageCount;
                }
                if (result.SmartPlacementFits > 0 && result.PreviewFits > 0 && result.SmartPlacementFits != result.PreviewFits && string.Equals(result.OverflowHandlingMode, "current", StringComparison.OrdinalIgnoreCase))
                {
                    result.Warnings.Add("Preview fits differs from SmartPlacement fits; layout still uses SmartPlacement geometry.");
                }
                if (result.RemainingCount > 0 && !IsTryFitMode(result.OverflowHandlingMode))
                {
                    result.Warnings.Add("Remaining copies require additional page(s), but preview currently shows only planned item(s).");
                }
                if (IsTryFitMode(result.OverflowHandlingMode) && result.CouldFitAllOnCurrentPage)
                {
                    result.Warnings.Add("All copies fit using adjusted spacing.");
                }
                if (IsTryFitMode(result.OverflowHandlingMode) && (!result.CouldFitAllOnCurrentPage || result.OverlapDetected || result.OutsideUsableAreaCount > 0))
                {
                    result.Warnings.Add("Could not fit all copies without overlap.");
                }

                result.Pages = BuildPages(request, result, pageBox, macroPreview);
                result.LabelMode = result.Pages.Any(page => page.Items.Count > 5) ? "compact-index" : "full-label";
                result.Warnings = Deduplicate(result.Warnings);
                PageLayoutPreviewPage firstPage = result.Pages.FirstOrDefault();
                if (firstPage != null)
                {
                    result.SvgPath = firstPage.SvgPath;
                    result.SvgDataUrl = firstPage.SvgDataUrl;
                }
                result.Success = true;
                result.Message = "Page layout preview generated.";
                return result;
            }
            catch (Exception ex)
            {
                result.Success = false;
                result.Message = "Page layout preview failed.";
                result.Warnings.Add(ShortError(ex));
                return result;
            }
            finally
            {
                stopwatch.Stop();
                result.ElapsedMs = stopwatch.ElapsedMilliseconds;
                WriteLog(request, result, odaPath, titleBlockDxfPath);
            }
        }

        public TitleBlockValidationResult ValidateTitleBlock(UserConfigurations configurations)
        {
            configurations = configurations ?? UserConfigurations.CreateDefault();
            List<string> candidates = ResolveTitleBlockCandidates(configurations.ApplicationDataFolder, configurations.DefaultSchematicTitleBlock);
            string path = ResolveTitleBlockPath(candidates);
            return new TitleBlockValidationResult
            {
                TitleBlockName = Safe(configurations.DefaultSchematicTitleBlock),
                TitleBlockPath = path ?? string.Empty,
                TestedTitleBlockPaths = candidates.ToArray(),
                TitleBlockFound = !string.IsNullOrWhiteSpace(path) && File.Exists(path),
                Message = !string.IsNullOrWhiteSpace(path) && File.Exists(path)
                    ? "Title block found."
                    : "Title block not found."
            };
        }

        private static PageLayoutPreviewRequest Normalize(PageLayoutPreviewRequest request)
        {
            request = request ?? new PageLayoutPreviewRequest();
            if (request.Quantity <= 0) request.Quantity = 1;
            request.ApplicationDataFolder = Safe(request.ApplicationDataFolder);
            request.DefaultSchematicTitleBlock = Safe(request.DefaultSchematicTitleBlock);
            request.MacroName = Safe(request.MacroName);
            request.MacroDisplayName = Safe(request.MacroDisplayName);
            request.PageMode = Safe(request.PageMode);
            request.TargetPageDescription = Safe(request.TargetPageDescription);
            request.PlacementStrategy = Safe(request.PlacementStrategy);
            request.OverflowHandlingMode = string.IsNullOrWhiteSpace(request.OverflowHandlingMode) ? "current" : Safe(request.OverflowHandlingMode);
            request.SourceOfPlacementPlan = Safe(request.SourceOfPlacementPlan);
            if (request.RequestedQuantity <= 0) request.RequestedQuantity = request.Quantity;

            if (request.UsableMaxX <= request.UsableMinX)
            {
                request.UsableMinX = 0;
                request.UsableMaxX = Math.Max(request.MacroWidth + 20, 420);
            }

            if (request.UsableMaxY <= request.UsableMinY)
            {
                request.UsableMinY = 40;
                request.UsableMaxY = Math.Max(request.UsableMinY + request.MacroHeight + 20, 297);
            }

            if (request.OffsetMaxX <= request.OffsetMinX && request.MacroWidth > 0)
            {
                request.OffsetMinX = 0;
                request.OffsetMaxX = request.MacroWidth;
                request.OffsetCenterX = request.MacroWidth / 2.0;
            }

            if (request.OffsetMaxY <= request.OffsetMinY && request.MacroHeight > 0)
            {
                request.OffsetMinY = 0;
                request.OffsetMaxY = request.MacroHeight;
                request.OffsetCenterY = request.MacroHeight / 2.0;
            }

            return request;
        }

        private static List<string> ResolveTitleBlockCandidates(string applicationDataFolder, string titleBlockName)
        {
            List<string> candidates = new List<string>();
            if (string.IsNullOrWhiteSpace(applicationDataFolder) || string.IsNullOrWhiteSpace(titleBlockName))
            {
                return candidates;
            }

            string titleBlockFolder = Path.Combine(applicationDataFolder, "TitleBlock");
            string name = titleBlockName.Trim();
            if (Path.IsPathRooted(name))
            {
                candidates.Add(name);
            }
            else
            {
                candidates.Add(Path.Combine(titleBlockFolder, name));
                string withoutExtension = Path.Combine(titleBlockFolder, Path.GetFileNameWithoutExtension(name));
                candidates.Add(withoutExtension + ".dwg");
                candidates.Add(withoutExtension + ".DWG");
                candidates.Add(withoutExtension + ".ewg");
                candidates.Add(withoutExtension + ".EWG");
            }

            return candidates.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        }

        private static string ResolveTitleBlockPath(List<string> candidates)
        {
            candidates = candidates ?? new List<string>();
            return candidates.FirstOrDefault(File.Exists) ?? candidates.FirstOrDefault() ?? string.Empty;
        }

        private static PageLayoutPreviewArea ResolvePageBox(PageLayoutPreviewRequest request, PageLayoutPreviewResult result, out string odaPath, out string dxfPath)
        {
            odaPath = string.Empty;
            dxfPath = string.Empty;

            if (result.TitleBlockFound)
            {
                try
                {
                    odaPath = new OdaPathResolver().Resolve() ?? string.Empty;
                    string warning;
                    string log;
                    string tempRoot = Path.Combine(GetCacheFolder("TitleBlockPreviewCache"), "convert-" + Guid.NewGuid().ToString("N"));
                    dxfPath = new OdaDxfConverter().ConvertToDxf(odaPath, result.TitleBlockPath, tempRoot, out warning, out log);
                    if (!string.IsNullOrWhiteSpace(warning))
                    {
                        result.Warnings.Add(warning);
                    }

                    DxfGeometryInfo info = new DxfGeometryReader().Read(dxfPath);
                    if (info.PageLimits != null && info.PageLimits.IsKnown && info.PageLimits.Width > 0 && info.PageLimits.Height > 0)
                    {
                        return new PageLayoutPreviewArea
                        {
                            MinX = info.PageLimits.MinX,
                            MinY = info.PageLimits.MinY,
                            MaxX = info.PageLimits.MaxX,
                            MaxY = info.PageLimits.MaxY,
                            Source = info.PageLimits.Source
                        };
                    }

                    result.Warnings.Add("Title block bounding box unavailable; fallback page used.");
                }
                catch (Exception ex)
                {
                    result.Warnings.Add("Title block conversion failed; fallback page used. " + ShortError(ex));
                }
            }
            else if (!string.IsNullOrWhiteSpace(request.DefaultSchematicTitleBlock))
            {
                result.Warnings.Add("Title block not found: " + request.DefaultSchematicTitleBlock);
            }
            else
            {
                result.Warnings.Add("Fallback page used. Configure Default schematic title block in Configurations.");
            }

            result.UsedFallbackPage = true;
            double margin = 20;
            double usableWidth = Math.Max(1, request.UsableMaxX - request.UsableMinX);
            double usableHeight = Math.Max(1, request.UsableMaxY - request.UsableMinY);
            double pageWidth = Math.Max(request.UsableMaxX + margin, Math.Max(420, usableWidth + margin * 2));
            double pageHeight = Math.Max(request.UsableMaxY + margin, Math.Max(297, usableHeight + margin * 2));
            return new PageLayoutPreviewArea
            {
                MinX = 0,
                MinY = 0,
                MaxX = pageWidth,
                MaxY = pageHeight,
                Source = "fallback"
            };
        }

        private static List<PageLayoutPreviewItem> BuildItems(PageLayoutPreviewRequest request, PageLayoutPreviewArea usableArea)
        {
            List<PageLayoutPreviewItem> source = request.Items != null && request.Items.Count > 0
                ? request.Items
                : new List<PageLayoutPreviewItem>
                {
                    new PageLayoutPreviewItem
                    {
                        MacroId = request.MacroId,
                        MacroName = request.MacroName,
                        DisplayName = request.MacroDisplayName,
                        QuantityIndex = 1,
                        PageNumber = request.TargetPageId <= 0 ? 1 : request.TargetPageId,
                        PageId = request.TargetPageId <= 0 ? 1 : request.TargetPageId,
                        X = request.PredictedX,
                        Y = request.PredictedY,
                        Width = request.MacroWidth,
                        Height = request.MacroHeight,
                        BboxMinX = request.PredictedX + request.OffsetMinX,
                        BboxMinY = request.PredictedY + request.OffsetMinY,
                        BboxMaxX = request.PredictedX + request.OffsetMaxX,
                        BboxMaxY = request.PredictedY + request.OffsetMaxY,
                        Label = request.MacroDisplayName,
                        Source = string.IsNullOrWhiteSpace(request.SourceOfPlacementPlan) ? "single-placement" : request.SourceOfPlacementPlan
                    }
                };

            foreach (PageLayoutPreviewItem item in source)
            {
                if (item.Width <= 0) item.Width = Math.Max(0, item.BboxMaxX - item.BboxMinX);
                if (item.Height <= 0) item.Height = Math.Max(0, item.BboxMaxY - item.BboxMinY);
                if (item.BboxMaxX <= item.BboxMinX && item.Width > 0)
                {
                    item.BboxMinX = item.X + request.OffsetMinX;
                    item.BboxMaxX = item.BboxMinX + item.Width;
                }
                if (item.BboxMaxY <= item.BboxMinY && item.Height > 0)
                {
                    item.BboxMinY = item.Y + request.OffsetMinY;
                    item.BboxMaxY = item.BboxMinY + item.Height;
                }

                item.MacroId = item.MacroId <= 0 ? request.MacroId : item.MacroId;
                item.MacroName = string.IsNullOrWhiteSpace(item.MacroName) ? request.MacroName : item.MacroName;
                item.DisplayName = string.IsNullOrWhiteSpace(item.DisplayName) ? request.MacroDisplayName : item.DisplayName;
                item.PageNumber = item.PageNumber <= 0 ? (request.TargetPageId <= 0 ? 1 : request.TargetPageId) : item.PageNumber;
                item.PageId = item.PageId <= 0 ? item.PageNumber : item.PageId;
                item.Label = string.IsNullOrWhiteSpace(item.Label) ? (item.DisplayName ?? item.MacroName) : item.Label;
                item.Source = string.IsNullOrWhiteSpace(item.Source) ? request.SourceOfPlacementPlan : item.Source;
                item.FitsUsableArea = item.BboxMinX >= usableArea.MinX
                    && item.BboxMinY >= usableArea.MinY
                    && item.BboxMaxX <= usableArea.MaxX
                    && item.BboxMaxY <= usableArea.MaxY;
                item.Fits = item.FitsUsableArea;
                item.OutsideReason = BuildOutsideReason(item, usableArea);
                item.OverflowReason = string.IsNullOrWhiteSpace(item.OverflowReason) ? item.OutsideReason : item.OverflowReason;
            }

            return source;
        }

        private static MacroSvgPreviewResult TryGenerateMacroPreview(PageLayoutPreviewRequest request, PageLayoutPreviewResult result)
        {
            try
            {
                MacroSvgPreviewResult preview = new MacroSvgPreviewService().Generate(request.MacroId, request.MacroName);
                if (preview == null || !preview.Success)
                {
                    return preview;
                }

                if (string.IsNullOrWhiteSpace(preview.SvgFragment) || preview.BoundingBox == null || !preview.BoundingBox.IsKnown)
                {
                    preview.Success = false;
                    preview.ErrorMessage = "Macro SVG fragment or bounding box was not generated.";
                }

                return preview;
            }
            catch (Exception ex)
            {
                result.Warnings.Add("Macro drawing preview unavailable; using bounding box.");
                return new MacroSvgPreviewResult
                {
                    MacroId = request.MacroId,
                    MacroName = request.MacroName,
                    ErrorMessage = ShortError(ex)
                };
            }
        }

        private static List<PageLayoutPreviewPage> BuildPages(PageLayoutPreviewRequest request, PageLayoutPreviewResult result, PageLayoutPreviewArea pageBox, MacroSvgPreviewResult macroPreview)
        {
            List<PageLayoutPreviewPage> pages = new List<PageLayoutPreviewPage>();
            IEnumerable<IGrouping<int, PageLayoutPreviewItem>> groups = result.Items
                .GroupBy(item => item.PageNumber <= 0 ? 1 : item.PageNumber)
                .OrderBy(group => group.Key);

            foreach (IGrouping<int, PageLayoutPreviewItem> group in groups)
            {
                PageLayoutPreviewPage page = new PageLayoutPreviewPage
                {
                    PageNumber = group.Key,
                    Description = group.Key == request.TargetPageId ? request.TargetPageDescription : "Page " + group.Key.ToString(CultureInfo.InvariantCulture),
                    Width = result.PageWidth,
                    Height = result.PageHeight,
                    UsableArea = result.UsableArea,
                    Items = group.ToList()
                };
                string svg = BuildSvg(request, result, pageBox, page, macroPreview);
                page.SvgPath = SaveSvg(svg, request, result.TitleBlockPath, page.PageNumber);
                page.SvgDataUrl = "data:image/svg+xml;base64," + Convert.ToBase64String(Encoding.UTF8.GetBytes(svg));
                pages.Add(page);
            }

            if (pages.Count == 0)
            {
                PageLayoutPreviewPage page = new PageLayoutPreviewPage
                {
                    PageNumber = request.TargetPageId <= 0 ? 1 : request.TargetPageId,
                    Description = request.TargetPageDescription,
                    Width = result.PageWidth,
                    Height = result.PageHeight,
                    UsableArea = result.UsableArea
                };
                string svg = BuildSvg(request, result, pageBox, page, macroPreview);
                page.SvgPath = SaveSvg(svg, request, result.TitleBlockPath, page.PageNumber);
                page.SvgDataUrl = "data:image/svg+xml;base64," + Convert.ToBase64String(Encoding.UTF8.GetBytes(svg));
                pages.Add(page);
            }

            return pages;
        }

        private static string BuildSvg(PageLayoutPreviewRequest request, PageLayoutPreviewResult result, PageLayoutPreviewArea pageBox, PageLayoutPreviewPage page, MacroSvgPreviewResult macroPreview)
        {
            double padding = Math.Max(8, Math.Min(pageBox.Width, pageBox.Height) * 0.03);
            Func<double, double> sx = x => x;
            Func<double, double> sy = y => pageBox.MaxY + pageBox.MinY - y;
            Func<double, double> sh = h => Math.Max(0.01, h);

            double contentMinX = Math.Min(pageBox.MinX, result.UsableArea.MinX);
            double contentMaxX = Math.Max(pageBox.MaxX, result.UsableArea.MaxX);
            double contentMinY = Math.Min(sy(pageBox.MaxY), sy(result.UsableArea.MaxY));
            double contentMaxY = Math.Max(sy(pageBox.MinY), sy(result.UsableArea.MinY));
            foreach (PageLayoutPreviewItem item in page.Items)
            {
                contentMinX = Math.Min(contentMinX, item.BboxMinX);
                contentMaxX = Math.Max(contentMaxX, item.BboxMaxX);
                contentMinY = Math.Min(contentMinY, sy(item.BboxMaxY));
                contentMaxY = Math.Max(contentMaxY, sy(item.BboxMinY));
            }

            double viewMinX = contentMinX - padding;
            double viewMinY = contentMinY - padding;
            double viewWidth = Math.Max(1, contentMaxX - contentMinX + padding * 2);
            double viewHeight = Math.Max(1, contentMaxY - contentMinY + padding * 2);
            string viewBox = F(viewMinX) + " " + F(viewMinY) + " " + F(viewWidth) + " " + F(viewHeight);
            result.SvgViewBox = viewBox;

            StringBuilder sb = new StringBuilder();
            sb.AppendLine("<?xml version=\"1.0\" encoding=\"UTF-8\"?>");
            sb.AppendLine("<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"100%\" height=\"100%\" viewBox=\"" + viewBox + "\" preserveAspectRatio=\"xMidYMid meet\">");
            sb.AppendLine("<rect x=\"" + F(viewMinX) + "\" y=\"" + F(viewMinY) + "\" width=\"" + F(viewWidth) + "\" height=\"" + F(viewHeight) + "\" fill=\"#ffffff\"/>");
            sb.AppendLine("<rect x=\"" + F(pageBox.MinX) + "\" y=\"" + F(sy(pageBox.MaxY)) + "\" width=\"" + F(pageBox.Width) + "\" height=\"" + F(pageBox.Height) + "\" fill=\"#ffffff\" stroke=\"#94a3b8\" stroke-width=\"1.2\" vector-effect=\"non-scaling-stroke\"/>");

            if (result.TitleBlockFound && !result.UsedFallbackPage)
            {
                sb.AppendLine("<g opacity=\"0.35\" stroke=\"#64748b\" stroke-width=\"0.8\" vector-effect=\"non-scaling-stroke\" fill=\"none\">");
                sb.AppendLine("<rect x=\"" + F(pageBox.MinX + 6) + "\" y=\"" + F(sy(pageBox.MaxY - 6)) + "\" width=\"" + F(Math.Max(1, pageBox.Width - 12)) + "\" height=\"" + F(Math.Max(1, pageBox.Height - 12)) + "\"/>");
                sb.AppendLine("<line x1=\"" + F(pageBox.MinX) + "\" y1=\"" + F(sy(pageBox.MinY + 36)) + "\" x2=\"" + F(pageBox.MaxX) + "\" y2=\"" + F(sy(pageBox.MinY + 36)) + "\"/>");
                sb.AppendLine("</g>");
            }

            PageLayoutPreviewArea area = result.UsableArea;
            sb.AppendLine("<rect x=\"" + F(sx(area.MinX)) + "\" y=\"" + F(sy(area.MaxY)) + "\" width=\"" + F(area.Width) + "\" height=\"" + F(sh(area.Height)) + "\" fill=\"rgba(14,165,233,0.055)\" stroke=\"#0284c7\" stroke-width=\"1.35\" stroke-dasharray=\"6 4\" vector-effect=\"non-scaling-stroke\"/>");

            bool compactLabels = page.Items.Count > 5;
            bool hasMacroSvg = macroPreview != null && macroPreview.Success && !string.IsNullOrWhiteSpace(macroPreview.SvgFragment) && macroPreview.BoundingBox != null && macroPreview.BoundingBox.IsKnown;
            foreach (PageLayoutPreviewItem item in page.Items)
            {
                string stroke = item.FitsUsableArea ? "#2563eb" : "#ea580c";
                string fill = item.FitsUsableArea ? "rgba(37,99,235,0.16)" : "rgba(249,115,22,0.20)";
                double x = item.BboxMinX;
                double y = sy(item.BboxMaxY);
                sb.AppendLine("<g>");
                sb.AppendLine("<title>" + Xml(BuildItemTooltip(item)) + "</title>");
                if (hasMacroSvg)
                {
                    double renderWidth = Math.Max(0.01, macroPreview.BoundingBox.Width);
                    double renderHeight = Math.Max(0.01, macroPreview.BoundingBox.Height);
                    double layoutWidth = Math.Max(0.01, item.Width);
                    double layoutHeight = Math.Max(0.01, sh(item.Height));
                    double scale = Math.Min(layoutWidth / renderWidth, layoutHeight / renderHeight);
                    double offsetX = x + Math.Max(0, (layoutWidth - renderWidth * scale) / 2.0);
                    double offsetY = y + Math.Max(0, (layoutHeight - renderHeight * scale) / 2.0);
                    sb.AppendLine("<g transform=\"translate(" + F(offsetX) + " " + F(offsetY) + ") scale(" + F(scale) + ")\">" + macroPreview.SvgFragment + "</g>");
                    if (!item.FitsUsableArea || PageLayoutDebugMode)
                    {
                        sb.AppendLine("<rect x=\"" + F(x) + "\" y=\"" + F(y) + "\" width=\"" + F(item.Width) + "\" height=\"" + F(sh(item.Height)) + "\" rx=\"1\" fill=\"none\" stroke=\"" + stroke + "\" stroke-width=\"" + (PageLayoutDebugMode ? "1.4" : "1") + "\" stroke-dasharray=\"" + (item.FitsUsableArea ? "4 3" : "3 2") + "\" vector-effect=\"non-scaling-stroke\"/>");
                    }
                }
                else
                {
                    sb.AppendLine("<rect x=\"" + F(x) + "\" y=\"" + F(y) + "\" width=\"" + F(item.Width) + "\" height=\"" + F(sh(item.Height)) + "\" rx=\"2\" fill=\"" + fill + "\" stroke=\"" + stroke + "\" stroke-width=\"2\" vector-effect=\"non-scaling-stroke\"/>");
                }

                if (PageLayoutDebugMode)
                {
                    sb.AppendLine("<circle cx=\"" + F(item.X) + "\" cy=\"" + F(sy(item.Y)) + "\" r=\"2.6\" fill=\"#111827\" stroke=\"#ffffff\" stroke-width=\"0.7\" vector-effect=\"non-scaling-stroke\"/>");
                }

                string label = compactLabels ? "#" + item.QuantityIndex.ToString(CultureInfo.InvariantCulture) : ShortLabel(item.Label);
                if ((!hasMacroSvg || PageLayoutDebugMode) && ((!compactLabels && item.Width > 18 && item.Height > 10) || (compactLabels && item.Width > 8 && item.Height > 8)))
                {
                    sb.AppendLine("<text x=\"" + F(x + 3) + "\" y=\"" + F(y + 10) + "\" font-family=\"Arial, sans-serif\" font-size=\"" + (compactLabels ? "6.8" : "7.8") + "\" fill=\"#0f172a\">" + Xml(label) + "</text>");
                }
                sb.AppendLine("</g>");
            }

            string title = string.IsNullOrWhiteSpace(page.Description) ? "Page layout preview" : page.Description;
            sb.AppendLine("<text x=\"" + F(pageBox.MinX + 4) + "\" y=\"" + F(sy(pageBox.MaxY) + 12) + "\" font-family=\"Arial, sans-serif\" font-size=\"9\" fill=\"#334155\">" + Xml(title) + "</text>");
            AppendLegend(sb, pageBox, sy);
            sb.AppendLine("</svg>");
            return sb.ToString();
        }

        private static void AppendLegend(StringBuilder sb, PageLayoutPreviewArea pageBox, Func<double, double> sy)
        {
            double x = pageBox.MinX + 6;
            double y = sy(pageBox.MinY + 10);
            sb.AppendLine("<g font-family=\"Arial, sans-serif\" font-size=\"7\" fill=\"#475569\">");
            sb.AppendLine("<line x1=\"" + F(x) + "\" y1=\"" + F(y) + "\" x2=\"" + F(x + 10) + "\" y2=\"" + F(y) + "\" stroke=\"#0284c7\" stroke-width=\"1.2\" stroke-dasharray=\"4 3\" vector-effect=\"non-scaling-stroke\"/><text x=\"" + F(x + 13) + "\" y=\"" + F(y + 2.5) + "\">Usable area</text>");
            sb.AppendLine("<rect x=\"" + F(x + 70) + "\" y=\"" + F(y - 5) + "\" width=\"9\" height=\"6\" fill=\"rgba(37,99,235,0.16)\" stroke=\"#2563eb\" stroke-width=\"1\" vector-effect=\"non-scaling-stroke\"/><text x=\"" + F(x + 82) + "\" y=\"" + F(y + 2.5) + "\">Planned macro</text>");
            sb.AppendLine("<rect x=\"" + F(x + 145) + "\" y=\"" + F(y - 5) + "\" width=\"9\" height=\"6\" fill=\"rgba(249,115,22,0.20)\" stroke=\"#ea580c\" stroke-width=\"1\" vector-effect=\"non-scaling-stroke\"/><text x=\"" + F(x + 157) + "\" y=\"" + F(y + 2.5) + "\">Out of usable area</text>");
            sb.AppendLine("<circle cx=\"" + F(x + 245) + "\" cy=\"" + F(y - 2) + "\" r=\"2.2\" fill=\"#111827\"/><text x=\"" + F(x + 250) + "\" y=\"" + F(y + 2.5) + "\">Insertion point</text>");
            sb.AppendLine("</g>");
        }

        private static string SaveSvg(string svg, PageLayoutPreviewRequest request, string titleBlockPath, int pageNumber)
        {
            string folder = GetCacheFolder("PageLayoutPreviewCache");
            string key = (request.MacroId.ToString(CultureInfo.InvariantCulture) + "_" + Safe(request.MacroName) + "_" + pageNumber.ToString(CultureInfo.InvariantCulture) + "_" + Safe(titleBlockPath) + "_" + PreviewVersion).GetHashCode().ToString("x", CultureInfo.InvariantCulture);
            string path = Path.Combine(folder, "page_layout_" + key + ".svg");
            File.WriteAllText(path, svg, Encoding.UTF8);
            return path;
        }

        private static string GetCacheFolder(string name)
        {
            string folder = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "SKA",
                "Automation_API",
                name);
            Directory.CreateDirectory(folder);
            return folder;
        }

        private static string BuildOutsideReason(PageLayoutPreviewItem item, PageLayoutPreviewArea area)
        {
            List<string> reasons = new List<string>();
            if (item.BboxMinX < area.MinX) reasons.Add("left");
            if (item.BboxMaxX > area.MaxX) reasons.Add("right");
            if (item.BboxMaxY > area.MaxY) reasons.Add("top");
            if (item.BboxMinY < area.MinY) reasons.Add("bottom");
            return string.Join(", ", reasons);
        }

        private static string BuildItemTooltip(PageLayoutPreviewItem item)
        {
            return "macroName=" + Safe(item.MacroName)
                + "\nindex=" + item.QuantityIndex.ToString(CultureInfo.InvariantCulture)
                + "\npageNumber=" + item.PageNumber.ToString(CultureInfo.InvariantCulture)
                + "\nX=" + F(item.X)
                + "\nY=" + F(item.Y)
                + "\nwidth=" + F(item.Width)
                + "\nheight=" + F(item.Height)
                + "\nfitsUsableArea=" + item.FitsUsableArea.ToString(CultureInfo.InvariantCulture)
                + "\noutsideReason=" + Safe(item.OutsideReason)
                + "\ndrawingMode=" + Safe(item.DrawingMode);
        }

        private static string ShortLabel(string value)
        {
            value = Safe(value);
            if (value.Length <= 22)
            {
                return value;
            }

            return value.Substring(0, 19) + "...";
        }

        private static List<string> Deduplicate(IEnumerable<string> warnings)
        {
            return (warnings ?? new string[0])
                .Where(warning => !string.IsNullOrWhiteSpace(warning))
                .Select(warning => warning.Trim())
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();
        }

        private static bool IsTryFitMode(string mode)
        {
            return string.Equals(mode, "try-fit-current-page", StringComparison.OrdinalIgnoreCase)
                || string.Equals(mode, "fit-current-page-adjusted", StringComparison.OrdinalIgnoreCase);
        }

        private static void WriteLog(PageLayoutPreviewRequest request, PageLayoutPreviewResult result, string odaPath, string titleBlockDxfPath)
        {
            try
            {
                string folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "SKA", "Automation_API");
                Directory.CreateDirectory(folder);
                string path = Path.Combine(folder, "page-layout-preview.log");
                StringBuilder sb = new StringBuilder();
                sb.AppendLine("---- " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture) + " ----");
                sb.AppendLine("macroId=" + request.MacroId.ToString(CultureInfo.InvariantCulture));
                sb.AppendLine("macroName=" + Safe(request.MacroName));
                sb.AppendLine("quantity=" + request.Quantity.ToString(CultureInfo.InvariantCulture));
                sb.AppendLine("requestedQuantity=" + result.RequestedQuantity.ToString(CultureInfo.InvariantCulture));
                sb.AppendLine("plannedItemCount=" + result.PlannedItemCount.ToString(CultureInfo.InvariantCulture));
                sb.AppendLine("selectedPageItemCount=" + result.SelectedPageItemCount.ToString(CultureInfo.InvariantCulture));
                sb.AppendLine("remainingCount=" + result.RemainingCount.ToString(CultureInfo.InvariantCulture));
                sb.AppendLine("pageCount=" + result.PageCount.ToString(CultureInfo.InvariantCulture));
                sb.AppendLine("activePreviewPage=" + result.ActivePreviewPage.ToString(CultureInfo.InvariantCulture));
                sb.AppendLine("overflowHandlingMode=" + Safe(result.OverflowHandlingMode));
                sb.AppendLine("activeMode=" + Safe(result.OverflowHandlingMode));
                sb.AppendLine("selectedOverflowHandlingMode=" + Safe(result.OverflowHandlingMode));
                sb.AppendLine("selectedPlanItemCount=" + result.SelectedPlanItemCount.ToString(CultureInfo.InvariantCulture));
                sb.AppendLine("selectedPageCount=" + result.SelectedPageCount.ToString(CultureInfo.InvariantCulture));
                sb.AppendLine("fitMode=" + Safe(result.FitMode));
                sb.AppendLine("svgViewBox=" + Safe(result.SvgViewBox));
                sb.AppendLine("macroPreviewMode=" + Safe(result.MacroPreviewMode));
                sb.AppendLine("macroPreviewSuccess=" + result.MacroPreviewSuccess.ToString(CultureInfo.InvariantCulture));
                sb.AppendLine("macroPreviewWarnings=" + string.Join(" | ", result.MacroPreviewWarnings ?? new List<string>()));
                sb.AppendLine("layoutGeometrySource=" + Safe(result.LayoutGeometrySource));
                sb.AppendLine("layoutWidth=" + F(result.LayoutWidth));
                sb.AppendLine("layoutHeight=" + F(result.LayoutHeight));
                sb.AppendLine("renderGeometrySource=" + Safe(result.RenderGeometrySource));
                sb.AppendLine("renderWidth=" + F(result.RenderWidth));
                sb.AppendLine("renderHeight=" + F(result.RenderHeight));
                sb.AppendLine("fitsSource=" + Safe(result.FitsSource));
                sb.AppendLine("smartPlacementFits=" + result.SmartPlacementFits.ToString(CultureInfo.InvariantCulture));
                sb.AppendLine("previewFits=" + result.PreviewFits.ToString(CultureInfo.InvariantCulture));
                if (result.SmartPlacementFits > 0 && result.PreviewFits > 0 && result.SmartPlacementFits != result.PreviewFits)
                {
                    sb.AppendLine("fitsWarning=previewFits differs from smartPlacementFits");
                }
                sb.AppendLine("currentFitsCount=" + result.CurrentFitsCount.ToString(CultureInfo.InvariantCulture));
                sb.AppendLine("currentRemainingCount=" + result.CurrentRemainingCount.ToString(CultureInfo.InvariantCulture));
                sb.AppendLine("previewPlannedCount=" + result.PreviewPlannedCount.ToString(CultureInfo.InvariantCulture));
                sb.AppendLine("previewPageCount=" + result.PreviewPageCount.ToString(CultureInfo.InvariantCulture));
                sb.AppendLine("minSpacingX=" + F(result.MinSpacingX));
                sb.AppendLine("minSpacingY=" + F(result.MinSpacingY));
                sb.AppendLine("adjustedSpacingX=" + F(result.AdjustedSpacingX));
                sb.AppendLine("adjustedSpacingY=" + F(result.AdjustedSpacingY));
                sb.AppendLine("adjustedGridRows=" + result.AdjustedGridRows.ToString(CultureInfo.InvariantCulture));
                sb.AppendLine("adjustedGridColumns=" + result.AdjustedGridColumns.ToString(CultureInfo.InvariantCulture));
                sb.AppendLine("overlapDetected=" + result.OverlapDetected.ToString(CultureInfo.InvariantCulture));
                sb.AppendLine("outsideUsableAreaCount=" + result.OutsideUsableAreaCount.ToString(CultureInfo.InvariantCulture));
                sb.AppendLine("couldFitAllOnCurrentPage=" + result.CouldFitAllOnCurrentPage.ToString(CultureInfo.InvariantCulture));
                sb.AppendLine("splitPageCount=" + result.SplitPageCount.ToString(CultureInfo.InvariantCulture));
                IEnumerable<string> pageItems = result.Pages == null
                    ? new string[0]
                    : result.Pages.Select(page => "Page " + page.PageNumber.ToString(CultureInfo.InvariantCulture) + ":" + page.Items.Count.ToString(CultureInfo.InvariantCulture));
                sb.AppendLine("previewPageItems=" + string.Join(" | ", pageItems));
                sb.AppendLine("labelMode=" + Safe(result.LabelMode));
                sb.AppendLine("sourceOfPlacementPlan=" + Safe(result.SourceOfPlacementPlan));
                sb.AppendLine("applicationDataFolder=" + Safe(request.ApplicationDataFolder));
                sb.AppendLine("titleBlockName=" + Safe(result.TitleBlockName));
                sb.AppendLine("titleBlockPath=" + Safe(result.TitleBlockPath));
                sb.AppendLine("testedTitleBlockPaths=" + string.Join(" | ", result.TestedTitleBlockPaths ?? new List<string>()));
                sb.AppendLine("titleBlockFound=" + result.TitleBlockFound.ToString(CultureInfo.InvariantCulture));
                sb.AppendLine("fallbackUsed=" + result.UsedFallbackPage.ToString(CultureInfo.InvariantCulture));
                sb.AppendLine("odaPath=" + Safe(odaPath));
                sb.AppendLine("titleBlockDxfPath=" + Safe(titleBlockDxfPath));
                sb.AppendLine("pageBoundingBox=0,0 - " + F(result.PageWidth) + "," + F(result.PageHeight));
                sb.AppendLine("usableArea=" + F(result.UsableArea.MinX) + "," + F(result.UsableArea.MinY) + " - " + F(result.UsableArea.MaxX) + "," + F(result.UsableArea.MaxY));
                sb.AppendLine("yConvention=" + Safe(result.YConvention));
                sb.AppendLine("macroWidth=" + F(request.MacroWidth) + " macroHeight=" + F(request.MacroHeight));
                sb.AppendLine("predictedX=" + F(request.PredictedX) + " predictedY=" + F(request.PredictedY));
                foreach (PageLayoutPreviewItem item in result.Items)
                {
                    sb.AppendLine("item[" + item.QuantityIndex.ToString(CultureInfo.InvariantCulture) + "] pageNumber=" + item.PageNumber.ToString(CultureInfo.InvariantCulture) + " x=" + F(item.X) + " y=" + F(item.Y) + " width=" + F(item.Width) + " height=" + F(item.Height) + " itemMinX=" + F(item.BboxMinX) + " itemMinY=" + F(item.BboxMinY) + " itemMaxX=" + F(item.BboxMaxX) + " itemMaxY=" + F(item.BboxMaxY) + " fitsUsableArea=" + item.FitsUsableArea.ToString(CultureInfo.InvariantCulture) + " outsideReason=" + Safe(item.OutsideReason) + " drawingMode=" + Safe(item.DrawingMode) + " source=" + Safe(item.Source));
                }
                sb.AppendLine("warnings=" + string.Join(" | ", Deduplicate(result.Warnings)));
                sb.AppendLine("elapsedMs=" + result.ElapsedMs.ToString(CultureInfo.InvariantCulture));
                sb.AppendLine("message=" + Safe(result.Message));
                File.AppendAllText(path, sb.ToString());
            }
            catch
            {
            }
        }

        private static string Safe(string value)
        {
            return (value ?? string.Empty).Trim();
        }

        private static string F(double value)
        {
            return value.ToString("0.###", CultureInfo.InvariantCulture);
        }

        private static string Xml(string value)
        {
            return Safe(value)
                .Replace("&", "&amp;")
                .Replace("<", "&lt;")
                .Replace(">", "&gt;")
                .Replace("\"", "&quot;");
        }

        private static string ShortError(Exception ex)
        {
            return ex == null ? string.Empty : ex.GetType().Name + ": " + ex.Message;
        }
    }

    public class TitleBlockValidationResult
    {
        public string TitleBlockName { get; set; }
        public string TitleBlockPath { get; set; }
        public string[] TestedTitleBlockPaths { get; set; }
        public bool TitleBlockFound { get; set; }
        public string Message { get; set; }

        public TitleBlockValidationResult()
        {
            TitleBlockName = string.Empty;
            TitleBlockPath = string.Empty;
            TestedTitleBlockPaths = new string[0];
            Message = string.Empty;
        }
    }
}
