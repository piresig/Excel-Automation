using EwAPI;
using System;
using System.IO;

namespace Automation_API.Services
{
    public class SolidWorksElectricalAutomationService
    {
        private readonly IEwApplicationX application;

        public SolidWorksElectricalAutomationService(IEwApplicationX application)
        {
            if (application == null)
            {
                throw new ArgumentNullException("application");
            }

            this.application = application;
        }

        public EwErrorCode RunExcelAutomation(string excelFilePath, string logFilePath)
        {
            if (string.IsNullOrWhiteSpace(excelFilePath))
            {
                throw new ArgumentException("Caminho do Excel nao informado.", "excelFilePath");
            }

            if (!File.Exists(excelFilePath))
            {
                throw new FileNotFoundException("Arquivo de configuracao nao encontrado.", excelFilePath);
            }

            EwErrorCode errorCode;
            IEwProjectX project = application.getEwProjectCurrent(out errorCode);
            if (project == null || errorCode != EwErrorCode.EW_NO_ERROR)
            {
                return errorCode;
            }

            IEwProjectExcelAutomationX excelAutomation = project.newEwProjectExcelAutomation(out errorCode);
            if (excelAutomation == null || errorCode != EwErrorCode.EW_NO_ERROR)
            {
                return errorCode;
            }

            errorCode = excelAutomation.setExcelFilePath(excelFilePath);
            if (errorCode != EwErrorCode.EW_NO_ERROR)
            {
                return errorCode;
            }

            if (!string.IsNullOrWhiteSpace(logFilePath))
            {
                errorCode = excelAutomation.setGenerateLog(true);
                if (errorCode != EwErrorCode.EW_NO_ERROR)
                {
                    return errorCode;
                }

                errorCode = excelAutomation.setLogFilePath(logFilePath);
                if (errorCode != EwErrorCode.EW_NO_ERROR)
                {
                    return errorCode;
                }
            }

            return excelAutomation.doExcelAutomation();
        }
    }
}
