using Automation_API.Domain;
using EwAPI;
using System;
using System.Globalization;
using System.IO;

namespace Automation_API.Services
{
    public class SweManufacturerPartSelectionService
    {
        private readonly IEwApplicationX application;

        public SweManufacturerPartSelectionService(IEwApplicationX application)
        {
            this.application = application;
        }

        public SweManufacturerPartSelectionResult SelectFromLibrary(SweManufacturerPartSelectionRequest request)
        {
            request = request ?? new SweManufacturerPartSelectionRequest();
            SweManufacturerPartSelectionResult result = new SweManufacturerPartSelectionResult
            {
                Source = "SWE_LIBRARY"
            };

            try
            {
                if (application == null)
                {
                    result.Message = "Could not connect to SOLIDWORKS Electrical.";
                    Log("selectManufacturerPartFromSweLibrary", request, result, "IEwDialogManufacturerPartSelectorX");
                    return result;
                }

                EwErrorCode errorCode = EwErrorCode.EW_UNDEFINED_ERROR;
                IEwDialogManufacturerPartSelectorX selector = application.getEwDialogManufacturerPartSelector(out errorCode);
                result.ErrorCode = errorCode.ToString();
                if (errorCode != EwErrorCode.EW_NO_ERROR)
                {
                    result.Message = BuildSelectorErrorMessage(errorCode);
                    Log("selectManufacturerPartFromSweLibrary", request, result, "IEwDialogManufacturerPartSelectorX");
                    return result;
                }

                if (selector == null)
                {
                    result.Message = "Could not open SWE manufacturer part library: selector object is null.";
                    Log("selectManufacturerPartFromSweLibrary", request, result, "IEwDialogManufacturerPartSelectorX");
                    return result;
                }

                ConfigureSelector(selector);

                object selected = selector.show(out errorCode);
                result.ErrorCode = errorCode.ToString();
                if (errorCode != EwErrorCode.EW_NO_ERROR)
                {
                    result.Message = BuildSelectorErrorMessage(errorCode);
                    Log("selectManufacturerPartFromSweLibrary", request, result, "IEwDialogManufacturerPartSelectorX");
                    return result;
                }

                IEwProjectManufacturerPartX part = FirstSelectedManufacturerPart(selected);
                if (part == null)
                {
                    result.Success = true;
                    result.Cancelled = true;
                    result.Message = "SWE manufacturer part library closed without selection.";
                    Log("selectManufacturerPartFromSweLibrary", request, result, "IEwDialogManufacturerPartSelectorX");
                    return result;
                }

                result.Success = true;
                result.Cancelled = false;
                result.Manufacturer = SafePartString(part, "manufacturer");
                result.Reference = SafePartString(part, "reference");
                result.Description = SafePartString(part, "description");
                result.Classification = SafePartString(part, "classification");
                result.Message = string.IsNullOrWhiteSpace(result.Reference)
                    ? "SWE manufacturer part selected, but no reference was returned."
                    : "SWE manufacturer part selected.";
                Log("selectManufacturerPartFromSweLibrary", request, result, "IEwDialogManufacturerPartSelectorX");
                return result;
            }
            catch (Exception ex)
            {
                result.Success = false;
                result.Cancelled = false;
                result.Message = "Could not open SWE manufacturer part library. " + ex.Message;
                Log("selectManufacturerPartFromSweLibrary", request, result, "IEwDialogManufacturerPartSelectorX");
                return result;
            }
        }

        private void ConfigureSelector(IEwDialogManufacturerPartSelectorX selector)
        {
            try
            {
                selector.setAllowMultiSelection(false);
                int projectId = SafeGetCurrentProjectId();
                if (projectId > 0)
                {
                    selector.setEwProjectID(projectId);
                }
            }
            catch
            {
            }
        }

        private int SafeGetCurrentProjectId()
        {
            try
            {
                EwErrorCode errorCode;
                IEwProjectX project = application.getEwProjectCurrent(out errorCode);
                if (errorCode != EwErrorCode.EW_NO_ERROR || project == null)
                {
                    return 0;
                }

                return project.getID();
            }
            catch
            {
                return 0;
            }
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

        private static string BuildSelectorErrorMessage(EwErrorCode errorCode)
        {
            switch (errorCode)
            {
                case EwErrorCode.EW_INVALID_OBJECT:
                    return "Could not open SWE manufacturer part library: invalid selector object.";
                case EwErrorCode.EW_PROJECT_NOTOPENED:
                    return "Could not open SWE manufacturer part library: no project is open in SWE.";
                case EwErrorCode.EW_UNDEFINED_ERROR:
                    return "Could not open SWE manufacturer part library: undefined SWE API error.";
                default:
                    return "Could not open SWE manufacturer part library: " + errorCode.ToString();
            }
        }

        private static string Safe(string value)
        {
            return string.IsNullOrWhiteSpace(value) ? string.Empty : value.Trim();
        }

        private static void Log(string action, SweManufacturerPartSelectionRequest request, SweManufacturerPartSelectionResult result, string api)
        {
            try
            {
                string folder = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "SKA",
                    "Automation_API");
                Directory.CreateDirectory(folder);
                string path = Path.Combine(folder, "manufacturer-part-selection-debug.log");
                string text =
                    "---- " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture) + " ----" + Environment.NewLine +
                    "action=" + action + Environment.NewLine +
                    "slotIndex=" + request.SlotIndex.ToString(CultureInfo.InvariantCulture) + Environment.NewLine +
                    "technicalCode=" + Safe(request.TechnicalCode) + Environment.NewLine +
                    "displayName=" + Safe(request.DisplayName) + Environment.NewLine +
                    "api=" + api + Environment.NewLine +
                    "errorCode=" + Safe(result.ErrorCode) + Environment.NewLine +
                    "cancelled=" + result.Cancelled.ToString(CultureInfo.InvariantCulture) + Environment.NewLine +
                    "selectedManufacturer=" + Safe(result.Manufacturer) + Environment.NewLine +
                    "selectedReference=" + Safe(result.Reference) + Environment.NewLine +
                    "selectedDescription=" + Safe(result.Description) + Environment.NewLine +
                    "selectedClassification=" + Safe(result.Classification) + Environment.NewLine +
                    "message=" + Safe(result.Message) + Environment.NewLine;
                File.AppendAllText(path, text);
            }
            catch
            {
            }
        }
    }

    public class SweManufacturerPartSelectionRequest
    {
        public int SlotIndex { get; set; }
        public string TechnicalCode { get; set; }
        public string DisplayName { get; set; }
        public string SuggestedManufacturer { get; set; }
        public string SuggestedReference { get; set; }
        public string Classification { get; set; }
    }

    public class SweManufacturerPartSelectionResult
    {
        public bool Success { get; set; }
        public bool Cancelled { get; set; }
        public string Manufacturer { get; set; }
        public string Reference { get; set; }
        public string Description { get; set; }
        public string Classification { get; set; }
        public string Source { get; set; }
        public string Message { get; set; }
        public string ErrorCode { get; set; }

        public SweManufacturerPartSelectionResult()
        {
            Manufacturer = string.Empty;
            Reference = string.Empty;
            Description = string.Empty;
            Classification = string.Empty;
            Source = string.Empty;
            Message = string.Empty;
            ErrorCode = string.Empty;
        }
    }
}
