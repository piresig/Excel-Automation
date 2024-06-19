using System;
using System.Windows.Forms;
using ClosedXML.Excel;
using EwAPI;
using System.IO;
using System.Drawing;

namespace Automation_API.Comandos
{
    public partial class Frm_Start : Form, EwAPI.EwCommandX
    {
        public EwAPI.IEwInteropFactoryX factory;
        public EwAPI.IEwApplicationX aplicacao;
        EwAPI.EwErrorCode erro = EwAPI.EwErrorCode.EW_UNDEFINED_ERROR;

        public string caminho_temp;

        public string projeto_excel;
        public Frm_Start()
        {
            InitializeComponent();

            string imgSKA = @"C:\Automation_API\Logo_SKA.png";
            pctBox_SKA.Image = Image.FromFile(imgSKA);
        }

        public string getName(out EwErrorCode errorCode)
        {
            errorCode = EwErrorCode.EW_NO_ERROR;
            return "EXASKA";
        }

        public string getDescription(out EwErrorCode errorCode)
        {
            errorCode = EwErrorCode.EW_NO_ERROR;
            return "Teste";
        }

        public int getFlags(out EwErrorCode errorCode)
        {
            errorCode = EwErrorCode.EW_NO_ERROR;
            return (int)(EwCommandType.kCommandSession | EwCommandType.kCommandNoUndoMarker);
        }

        EwErrorCode IEwCommandX.execute(EwCommandContextX iCommandContextX)
        {
            Frm_Start uf = new Frm_Start();
            uf.factory = new EwInteropFactoryX();
            uf.aplicacao = uf.factory.getEwApplication("4926A172437B649E1CC215D6820D10E279827EA6A735549D479F05A88D565E37DF1D32E499299E08E3D51521709C7EF7324C72764336DBEA61A6E0BD724B39", out erro);
            uf.ShowDialog();
            return erro;
        }
        public bool disconnectFromEwApi()
        {
            return true;
        }

        //Botão apenas para voltar a tarefa (pode ser excluido)
        private void btn_voltar_Click(object sender, EventArgs e)
        {
            this.Close();
        }


        // Botão para criar um projeto novo via Excel
        private void btn_criar_Click(object sender, EventArgs e)
        {
            IEwEnvironmentX ambiente = aplicacao.getEwEnvironment(out erro);
            //caminho_temp = ambiente.getWorkingFolder(out erro) + "XlsAutomation\\Template\\Autotion_SKA.xlsx";
            caminho_temp = "C:\\Automation_API\\Autotion_SKA.xlsx";

            SaveFileDialog saveFileDialog1 = new SaveFileDialog();
            saveFileDialog1.Filter = "Arquivos do Excel (*.xlsx)|*.xlsx|Todos os Arquivos (*.*)|*.*";
            saveFileDialog1.Title = "Salvar arquivo";

            DialogResult result = saveFileDialog1.ShowDialog();

            if (result == DialogResult.OK)
            {
                try
                {
                    string templatePath = Path.Combine(caminho_temp);

                    using (var workbook = new XLWorkbook(templatePath))
                    {
                        var newWorksheet = workbook.Worksheet(1);

                        workbook.SaveAs(saveFileDialog1.FileName);

                        projeto_excel = saveFileDialog1.FileName;

                        MessageBox.Show("Arquivo salvo com sucesso!");

                        this.Close();
                        this.Hide();
                        Frm_MenuExcel frm_MenuExcel = new Frm_MenuExcel(projeto_excel);
                        frm_MenuExcel.ShowDialog();
                    }
                }
                catch (Exception ex)
                {
                    MessageBox.Show("Erro ao salvar o arquivo: " + ex.Message);
                }
            }
        }


        // Botão para abrir projetos já criados e possiveis ajustes em projetos feitos
        private void btn_abrir_Click(object sender, EventArgs e)
        {
            OpenFileDialog openFileDialog = new OpenFileDialog();
            openFileDialog.Filter = "Arquivos do Excel|*.xlsx;*.xls|Todos os Arquivos|*.*";
            openFileDialog.Title = "Selecione o arquivo do Excel";

            if (openFileDialog.ShowDialog() == DialogResult.OK)
            {
                string caminhoArquivo = openFileDialog.FileName;

                MessageBox.Show("Arquivo selecionado com sucesso!!");
                
                this.Close();
                this.Hide();
                using (Frm_MenuExcel frm_MenuExcel = new Frm_MenuExcel(caminhoArquivo))
                {
                    frm_MenuExcel.ShowDialog();
                }
            }
        }

        //Botão de importe de projetos
        private void btn_importar_Click(object sender, EventArgs e)
        {
            EwProjectX Projeto = aplicacao.getEwProjectCurrent(out erro);

            if(Projeto == null)
            {
                MessageBox.Show("Abra um projeto dentro do Solidworks Electrical, para importar a planilha");
            }
            else
            {
                EwProjectExcelAutomationX ProjetoEA = Projeto.newEwProjectExcelAutomation(out erro);
                EwEnvironmentX ambiente = aplicacao.getEwEnvironment(out erro);
                string template = Caminho();
                IEwXLSBookX planilha = aplicacao.newEwXLSBook(out erro);
                planilha.load(template);
                ProjetoEA.setExcelFilePath(template);
                Projeto.open(EwOpenProjectMode.kOpenForWrite);
                erro = ProjetoEA.doExcelAutomation();
                ProjetoEA.getGenerateLog(out erro);

                MessageBox.Show("Projeto Imnportado para o Solidworks Electrical!!!");

                this.Close();

            }
        }

        public string Caminho()
        {
            string caminho = null;
            OpenFileDialog openFileDialog = new OpenFileDialog();
            openFileDialog.Filter = "Arquivos do Excel|*.xlsx;*.xls|Todos os Arquivos|*.*";
            openFileDialog.Title = "Selecione o arquivo do Excel";

            if (openFileDialog.ShowDialog() == DialogResult.OK)
            {
                caminho = openFileDialog.FileName;
            }  
            return caminho;
        }

        private void Frm_Start_Load(object sender, EventArgs e)
        {

        }
    }
}
