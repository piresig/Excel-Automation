using System;
using System.Runtime.InteropServices;
using EwAPI;
using Automation_API.Comandos;

namespace Automation_API
{
    [ComVisible(true)]
    [Guid("5d22330f-3d16-4571-8d21-2554cd28fbd2")]
    public class Prog_Excel : EwAPI.EwAddIn
    {
        IEwApplicationX Aplication_TS; //Item necessario para iniciar uma aplicação
        IEwInteropFactoryX Factur_TS;
        EwErrorCode codigo_erro;

        public bool connectToEwAPI(object ewInteropFactory)
        {
            Factur_TS = (IEwInteropFactoryX)ewInteropFactory;
            if (Factur_TS == null)
                return false;


            codigo_erro = EwErrorCode.EW_UNDEFINED_ERROR;// codigo de erro
            Aplication_TS = Factur_TS.getEwApplication("4926A172437B649E1CC215D6820D10E279827EA6A735549D479F05A88D565E37DF1D32E499299E08E3D51521709C7EF7324C72764336DBEA61A6E0BD724B3907EC0BD176894FAE9106F5AB9A", out codigo_erro);
            if ((codigo_erro != EwErrorCode.EW_NO_ERROR) || (Aplication_TS == null))
                return false;


            Ribbon();
            Comandos();
            


            return true;
        }

        public bool disconnectFromEwApi()
        {
            return true;
        }

        [ComRegisterFunctionAttribute]
        public static void RegisterFunction(Type t)
        {
            try
            {
                Microsoft.Win32.RegistryKey hklm = Microsoft.Win32.Registry.LocalMachine;
                Microsoft.Win32.RegistryKey hkcu = Microsoft.Win32.Registry.CurrentUser;
                string keyname = "SOFTWARE\\Trace Software\\Electrical\\AddIns\\{" + t.GUID.ToString() + "}";
                Microsoft.Win32.RegistryKey addinkey = hklm.CreateSubKey(keyname);
                addinkey.SetValue(null, 0);
                addinkey.SetValue("Description", "A Automação de Projetos Elétricos da SKA");
                addinkey.SetValue("Title", "AutomateExcel.Pro - SKA");
                addinkey.SetValue("Path", System.Reflection.Assembly.GetExecutingAssembly().Location);
                addinkey = hkcu.CreateSubKey(keyname);
                addinkey.SetValue("StartUp", Convert.ToInt32(1), Microsoft.Win32.RegistryValueKind.DWord);
            }
            catch (System.NullReferenceException nl)
            {
                Console.WriteLine("There was a problem registering this dll. \n\"" + nl.Message + "\"");
            }
            catch (System.Exception e)
            {
                Console.WriteLine(e.Message);
            }
        }
        [ComUnregisterFunctionAttribute]
        public static void UnregisterFunction(Type t)
        {
            try
            {
                Microsoft.Win32.RegistryKey hklm = Microsoft.Win32.Registry.LocalMachine;
                Microsoft.Win32.RegistryKey hkcu = Microsoft.Win32.Registry.CurrentUser;
                string keyname = "Software\\Trace Software\\Electrical\\AddIns\\{" + t.GUID.ToString() + "}";
                hklm.DeleteSubKey(keyname);
                hkcu.DeleteSubKey(keyname);
            }
            catch (System.NullReferenceException nl)
            {
                Console.WriteLine("There was a problem unregistering this dll: " + nl.Message);
            }
            catch (System.Exception e)
            {
                Console.WriteLine("There was a problem unregistering this dll: " + e.Message);
            }
        }
        public void Ribbon()
        {
            IEwRibbonX ribbon = Aplication_TS.getEwRibbon(out codigo_erro);
            IEwRibbonTabX SKA = ribbon.addTab("Aplicativos SKA", out codigo_erro);
            IEwRibbonGroupX Automation = SKA.insertGroup("Plataforma SKA", 0, out codigo_erro);

            IEwRibbonControlX Boton_First = Automation.addControl(EwRibbonControlType.kControlButton,"EXASKA", out codigo_erro);

            Boton_First.setCaption("EXA");
            Boton_First.setIconFromImage("C:\\Automation_API\\automacao.png", EwRibbonButtonSize.kButtonSize64);
            Boton_First.setStyle(EwRibbonButtonStyle.kButtonIconAndCaptionBelow);

        }

        public void Comandos()
        {
            IEwCommandManagerX ewCommandManager = (IEwCommandManagerX)this.Aplication_TS.getEwCommandManager(out codigo_erro);
            Frm_Start Comand1 = new Frm_Start();

            ewCommandManager.addCommand(Comand1);
        }
    }
}
