using Automation_API.Domain;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace Automation_API.Services
{
    public class MacroComponentSlotBuilder
    {
        private static readonly Regex VariableRegex = new Regex("^%?(?<body>[^%]+)%?$", RegexOptions.Compiled);
        private static readonly Regex ManufacturerPartRegex = new Regex("^%?(?<kind>MANUFPART|MANUFACTURER)(?<index>\\d*)%?$", RegexOptions.Compiled | RegexOptions.IgnoreCase);
        private static readonly Regex SlotRegex = new Regex("^(?<prefix>.*?)[_\\-]?(?<index>\\d+)$", RegexOptions.Compiled);

        public List<MacroComponentSlot> Build(IEnumerable<MacroVariableAssignment> variables)
        {
            Dictionary<string, SlotDraft> drafts = new Dictionary<string, SlotDraft>(StringComparer.OrdinalIgnoreCase);

            foreach (MacroVariableAssignment variable in variables ?? new List<MacroVariableAssignment>())
            {
                if (variable == null || string.IsNullOrWhiteSpace(variable.Name))
                {
                    continue;
                }

                ParsedVariable parsed = Parse(variable.Name);
                if (parsed.Kind == VariableKind.Unknown)
                {
                    continue;
                }

                SlotDraft draft;
                if (!drafts.TryGetValue(parsed.SlotKey, out draft))
                {
                    draft = new SlotDraft
                    {
                        SlotKey = parsed.SlotKey,
                        SlotIndex = parsed.SlotIndex
                    };
                    drafts[parsed.SlotKey] = draft;
                }

                draft.RelatedVariableNames.Add(variable.Name);
                draft.ComponentTag = FirstNonEmpty(draft.ComponentTag, variable.ComponentTag);
                draft.ComponentName = FirstNonEmpty(draft.ComponentName, variable.ComponentName);
                draft.PreviewPath = FirstNonEmpty(draft.PreviewPath, variable.PreviewPath);
                if (parsed.Kind == VariableKind.Manufacturer && string.IsNullOrWhiteSpace(draft.ManufacturerVariableName))
                {
                    draft.ManufacturerVariableName = variable.Name;
                    draft.ManufacturerValue = variable.Value ?? string.Empty;
                }
                else if (parsed.Kind == VariableKind.Reference && string.IsNullOrWhiteSpace(draft.ReferenceVariableName))
                {
                    draft.ReferenceVariableName = variable.Name;
                    draft.ReferenceValue = variable.Value ?? string.Empty;
                }
                else if (parsed.Kind == VariableKind.Description && string.IsNullOrWhiteSpace(draft.DescriptionVariableName))
                {
                    draft.DescriptionVariableName = variable.Name;
                    draft.DescriptionValue = variable.Value ?? string.Empty;
                }
            }

            return drafts.Values
                .Where(d => !string.IsNullOrWhiteSpace(d.ManufacturerVariableName) || !string.IsNullOrWhiteSpace(d.ReferenceVariableName))
                .OrderBy(d => d.SlotIndex < 0 ? int.MaxValue : d.SlotIndex)
                .ThenBy(d => d.SlotKey, StringComparer.OrdinalIgnoreCase)
                .Select(ToSlot)
                .ToList();
        }

        private static MacroComponentSlot ToSlot(SlotDraft draft)
        {
            List<string> names = draft.RelatedVariableNames
                .Where(n => !string.IsNullOrWhiteSpace(n))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();

            return new MacroComponentSlot
            {
                SlotKey = draft.SlotKey,
                SlotIndex = draft.SlotIndex,
                DisplayName = ResolveDisplayName(draft),
                ManufacturerVariableName = draft.ManufacturerVariableName ?? string.Empty,
                ManufacturerValue = draft.ManufacturerValue ?? string.Empty,
                ReferenceVariableName = draft.ReferenceVariableName ?? string.Empty,
                ReferenceValue = draft.ReferenceValue ?? string.Empty,
                DescriptionVariableName = draft.DescriptionVariableName ?? string.Empty,
                DescriptionValue = draft.DescriptionValue ?? string.Empty,
                ComponentTag = draft.ComponentTag ?? string.Empty,
                ComponentName = draft.ComponentName ?? string.Empty,
                PreviewPath = draft.PreviewPath ?? string.Empty,
                PreviewAvailable = !string.IsNullOrWhiteSpace(draft.PreviewPath),
                PreviewLabel = string.IsNullOrWhiteSpace(draft.PreviewPath) ? "Preview unavailable" : "Preview",
                PreviewFailureReason = string.IsNullOrWhiteSpace(draft.PreviewPath) ? ResolvePreviewFailureReason(draft) : string.Empty,
                HasManufacturerVariable = !string.IsNullOrWhiteSpace(draft.ManufacturerVariableName),
                HasReferenceVariable = !string.IsNullOrWhiteSpace(draft.ReferenceVariableName),
                RelatedVariableNames = names
            };
        }

        private static string ResolvePreviewFailureReason(SlotDraft draft)
        {
            if (string.IsNullOrWhiteSpace(draft.ComponentTag) && string.IsNullOrWhiteSpace(draft.ComponentName))
            {
                return "symbol not resolved";
            }

            return "thumbnail generation not implemented";
        }

        private static string ResolveDisplayName(SlotDraft draft)
        {
            string tag = CleanDisplayText(draft.ComponentTag);
            string name = CleanDisplayText(draft.ComponentName);

            if (!string.IsNullOrWhiteSpace(tag) && !string.IsNullOrWhiteSpace(name))
            {
                if (string.Equals(tag, name, StringComparison.OrdinalIgnoreCase))
                {
                    return tag;
                }

                return tag + " - " + name;
            }

            if (!string.IsNullOrWhiteSpace(tag))
            {
                return tag;
            }

            if (!string.IsNullOrWhiteSpace(name))
            {
                return name;
            }

            return draft.SlotIndex > 0
                ? "Component " + draft.SlotIndex.ToString(CultureInfo.InvariantCulture)
                : "Component";
        }

        private static string CleanDisplayText(string value)
        {
            string text = (value ?? string.Empty).Trim();
            if (string.IsNullOrWhiteSpace(text))
            {
                return string.Empty;
            }

            if (VariableRegex.IsMatch(text))
            {
                return string.Empty;
            }

            return text.Length > 80 ? text.Substring(0, 80).Trim() : text;
        }

        private static string FirstNonEmpty(string current, string next)
        {
            return string.IsNullOrWhiteSpace(current) ? (next ?? string.Empty).Trim() : current;
        }

        private static ParsedVariable Parse(string variableName)
        {
            Match match = VariableRegex.Match((variableName ?? string.Empty).Trim());
            if (!match.Success)
            {
                return ParsedVariable.Unknown;
            }

            string body = RemoveDiacritics(match.Groups["body"].Value).ToUpperInvariant();
            Match manufacturerPartMatch = ManufacturerPartRegex.Match(body);
            if (manufacturerPartMatch.Success)
            {
                string indexText = manufacturerPartMatch.Groups["index"].Value;
                int exactSlotIndex = 0;
                string exactSlotKey = "base";
                if (!string.IsNullOrWhiteSpace(indexText))
                {
                    int.TryParse(indexText, NumberStyles.Integer, CultureInfo.InvariantCulture, out exactSlotIndex);
                    if (exactSlotIndex <= 0)
                    {
                        return ParsedVariable.Unknown;
                    }

                    exactSlotKey = exactSlotIndex.ToString(CultureInfo.InvariantCulture);
                }

                return new ParsedVariable
                {
                    Kind = string.Equals(manufacturerPartMatch.Groups["kind"].Value, "MANUFACTURER", StringComparison.OrdinalIgnoreCase)
                        ? VariableKind.Manufacturer
                        : VariableKind.Reference,
                    SlotKey = exactSlotKey,
                    SlotIndex = exactSlotIndex
                };
            }

            Match slotMatch = SlotRegex.Match(body);
            string prefix = slotMatch.Success ? slotMatch.Groups["prefix"].Value : body;
            string slotKey = slotMatch.Success ? slotMatch.Groups["index"].Value : "default";
            int slotIndex = 1;
            if (slotMatch.Success)
            {
                int.TryParse(slotKey, NumberStyles.Integer, CultureInfo.InvariantCulture, out slotIndex);
            }

            return new ParsedVariable
            {
                Kind = Classify(prefix),
                SlotKey = slotKey,
                SlotIndex = slotIndex <= 0 ? 1 : slotIndex
            };
        }

        private static VariableKind Classify(string prefix)
        {
            string compact = (prefix ?? string.Empty).Replace("_", string.Empty).Replace("-", string.Empty).Replace(".", string.Empty);

            if (ContainsAny(compact, "FABRICANTE", "MANUFACTURER", "MANUF", "MAKER"))
            {
                return VariableKind.Manufacturer;
            }

            if (ContainsAny(compact, "REFERENCIA", "REFERENCE", "MANUFPART", "PARTNUMBER", "CATALOG", "REF", "PART"))
            {
                return VariableKind.Reference;
            }

            if (ContainsAny(compact, "DESCRICAO", "DESCRIPTION", "DESC"))
            {
                return VariableKind.Description;
            }

            return VariableKind.Unknown;
        }

        private static bool ContainsAny(string value, params string[] tokens)
        {
            return tokens.Any(t => value.IndexOf(t, StringComparison.OrdinalIgnoreCase) >= 0);
        }

        private static string RemoveDiacritics(string value)
        {
            string normalized = (value ?? string.Empty).Normalize(NormalizationForm.FormD);
            StringBuilder builder = new StringBuilder();
            foreach (char c in normalized)
            {
                if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)
                {
                    builder.Append(c);
                }
            }

            return builder.ToString().Normalize(NormalizationForm.FormC);
        }

        private enum VariableKind
        {
            Unknown,
            Manufacturer,
            Reference,
            Description
        }

        private class ParsedVariable
        {
            public static readonly ParsedVariable Unknown = new ParsedVariable { Kind = VariableKind.Unknown, SlotKey = "default", SlotIndex = 1 };
            public VariableKind Kind { get; set; }
            public string SlotKey { get; set; }
            public int SlotIndex { get; set; }
        }

        private class SlotDraft
        {
            public string SlotKey { get; set; }
            public int SlotIndex { get; set; }
            public string ManufacturerVariableName { get; set; }
            public string ManufacturerValue { get; set; }
            public string ReferenceVariableName { get; set; }
            public string ReferenceValue { get; set; }
            public string DescriptionVariableName { get; set; }
            public string DescriptionValue { get; set; }
            public string ComponentTag { get; set; }
            public string ComponentName { get; set; }
            public string PreviewPath { get; set; }
            public List<string> RelatedVariableNames { get; set; }

            public SlotDraft()
            {
                RelatedVariableNames = new List<string>();
            }
        }
    }
}
