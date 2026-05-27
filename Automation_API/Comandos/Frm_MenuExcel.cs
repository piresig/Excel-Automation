using Automation_API.Services;
using EwAPI;
using System;
using System.IO;
using System.Windows.Forms;

namespace Automation_API.Comandos
{
    public partial class Frm_MenuExcel : Form
    {
        private readonly string projetoExcel;

        public Frm_MenuExcel(string arquivo)
        {
            InitializeComponent();

            projetoExcel = string.IsNullOrWhiteSpace(arquivo)
                ? AppPaths.EnsureExcelAutomationFile(null, this)
                : arquivo;

            Text = "AutomateExcel.Pro - " + Path.GetFileName(projetoExcel);
        }

        public bool disconnectFromEwApi()
        {
            return true;
        }

        private void OpenWebInterface()
        {
            using (ExcelConfigurationStore store = new ExcelConfigurationStore(projetoExcel))
            {
                store.Save();
            }

            using (Frm_ExaWebHost frm = new Frm_ExaWebHost(projetoExcel, null))
            {
                frm.ShowDialog(this);
            }
        }

        private void Frm_MenuExcel_Load(object sender, EventArgs e)
        {
            Hide();
            OpenWebInterface();
            Close();
        }

        private void btn_AdicionaMacro_Click(object sender, EventArgs e)
        {
            OpenWebInterface();
        }

        private void btn_EditarCircuito_Click(object sender, EventArgs e)
        {
            OpenWebInterface();
        }

        private void btn_ExcluirCircuito_Click(object sender, EventArgs e)
        {
            OpenWebInterface();
        }

        private void btn_duplicaCircutos_Click(object sender, EventArgs e)
        {
            OpenWebInterface();
        }

        private void btn_voltaMenu_Click(object sender, EventArgs e)
        {
            Close();
        }

        private void txtBox_Pesquisa_TextChanged(object sender, EventArgs e)
        {
        }

        private void txtBox_DuplicaCircuito_KeyPress(object sender, KeyPressEventArgs e)
        {
            if (!char.IsControl(e.KeyChar) && !char.IsDigit(e.KeyChar))
            {
                e.Handled = true;
            }
        }
    }
}
