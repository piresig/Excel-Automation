using System;
using System.Drawing;
using System.IO;
using System.Windows.Forms;
using Automation_API.Services;
using EwAPI;

namespace Automation_API.Comandos
{
    public partial class Frm_Start : Form, EwAPI.EwCommandX
    {
        private const string EwApiKey = "4926A172437B649E1CC215D6820D10E279827EA6A735549D479F05A88D565E37DF1D32E499299E08E3D51521709C7EF7324C72764336DBEA61A6E0BD724B3907EC0BD176894FAE9106F5AB9A";

        public EwAPI.IEwInteropFactoryX factory;
        public EwAPI.IEwApplicationX aplicacao;
        private EwAPI.EwErrorCode erro = EwAPI.EwErrorCode.EW_UNDEFINED_ERROR;

        public string caminho_temp;
        public string projeto_excel;

        public Frm_Start()
        {
            InitializeComponent();

            string imgSKA = AppPaths.GetInstalledAssetPath("Logo_SKA.png");
            if (!string.IsNullOrEmpty(imgSKA) && File.Exists(imgSKA))
            {
                pctBox_SKA.Image = Image.FromFile(imgSKA);
            }
        }

        public string getName(out EwErrorCode errorCode)
        {
            errorCode = EwErrorCode.EW_NO_ERROR;
            return "EXASKA";
        }

        public string getDescription(out EwErrorCode errorCode)
        {
            errorCode = EwErrorCode.EW_NO_ERROR;
            return "AutomateExcel.Pro - SKA";
        }

        public int getFlags(out EwErrorCode errorCode)
        {
            errorCode = EwErrorCode.EW_NO_ERROR;
            return (int)(EwCommandType.kCommandSession | EwCommandType.kCommandNoUndoMarker);
        }

        EwErrorCode IEwCommandX.execute(EwCommandContextX iCommandContextX)
        {
            try
            {
                InicializarAplicacaoEw();
                AbrirNovaInterface();
                return EwErrorCode.EW_NO_ERROR;
            }
            catch (Exception ex)
            {
                MessageBox.Show("Falha ao abrir o AutomateExcel.Pro: " + ex.Message);
                return erro;
            }
        }

        private void InicializarAplicacaoEw()
        {
            if (factory == null)
            {
                factory = new EwInteropFactoryX();
            }

            if (aplicacao == null)
            {
                aplicacao = factory.getEwApplication(EwApiKey, out erro);
            }
        }

        private void AbrirNovaInterface()
        {
            string arquivoPadrao = AppPaths.EnsureExcelAutomationFile(aplicacao, this);
            using (ExcelConfigurationStore store = new ExcelConfigurationStore(arquivoPadrao))
            {
                store.Save();
            }

            using (Frm_ExaWebHost frm = new Frm_ExaWebHost(arquivoPadrao, aplicacao))
            {
                frm.ShowDialog();
            }
        }

        public bool disconnectFromEwApi()
        {
            return true;
        }

        private void btn_voltar_Click(object sender, EventArgs e)
        {
            this.Close();
        }

        private void btn_criar_Click(object sender, EventArgs e)
        {
            AbrirNovaInterface();
            this.Close();
        }

        private void btn_abrir_Click(object sender, EventArgs e)
        {
            AbrirNovaInterface();
            this.Close();
        }

        private void btn_importar_Click(object sender, EventArgs e)
        {
            AbrirNovaInterface();
            this.Close();
        }

        public string Caminho()
        {
            return AppPaths.EnsureExcelAutomationFile(aplicacao, this);
        }

        private void Frm_Start_Load(object sender, EventArgs e)
        {
        }
    }
}
