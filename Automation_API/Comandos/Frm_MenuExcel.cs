using EwAPI;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using ClosedXML.Excel;

namespace Automation_API.Comandos
{
    public partial class Frm_MenuExcel : Form
    {

        //objetos para uso da API do SWE
        public IEwInteropFactoryX factory;
        public IEwApplicationX aplicacao;
        EwErrorCode erro;


        public string projeto_excel;
        public string nome_sheet = "Sheet1";
        string nomeArquivo;
        string newMacro = "Adicionar";
        string editMacro = "Editar";

        //Quando chama e executa o Formulario
        public Frm_MenuExcel(string arquivo)
        {
            InitializeComponent();
            projeto_excel = arquivo;

            EwErrorCode erro = EwErrorCode.EW_UNDEFINED_ERROR;
            factory = new EwInteropFactoryX();
            aplicacao = factory.getEwApplication("4926A172437B649E1CC215D6820D10E279827EA6A735549D479F05A88D565E37DF1D32E499299E08E3D51521709C7EF7324C72764336DBEA61A6E0BD724B39", out erro);

            nomeArquivo = Path.GetFileName(arquivo);
            this.Text = nomeArquivo;

            //lbl_Projeto.Text = nomeArquivo;

            ListBox_Circuitos();

        }

        public bool disconnectFromEwApi()
        {
            return true;
        }

        //Comandos Executados pelos Botões

        //Seleciona a macro que será manipulada e suas Variavei
        private void btn_AdicionaMacro_Click(object sender, EventArgs e)
        {
            try
            {
                int linhaVazia = LinhaDisponivel(projeto_excel, nome_sheet, "A");

                List<string> parametrosUni = new List<string>();

                //object Cod_macro;
                IEwDialogMacroSelectorX Macro_menu = aplicacao.getEwDialogMacroSelector(out erro);
                int idMacro = SelecionarMacro();

               
               if (idMacro == -1)
               {
                    MessageBox.Show("Selecione uma macro");
                    this.BringToFront();
                    return;
               }

              
                EwEnvironmentX amb = aplicacao.getEwEnvironment(out erro);
                EwProjectManagerX macro = amb.getEwMacroManager(out erro);
                EwProjectX ewProjectById = macro.findEwProjectByID(idMacro, out erro);
                ewProjectById.open(EwOpenProjectMode.kOpenForWrite);
                string nomeMacro = ewProjectById.getName(out erro); //Nome da Macro

                object[] lista_parametros = (object[])ewProjectById.getMacroVariables(out erro); //Aqui fica alocado as Variaveis do item

                HashSet<string> parametrosUnicos = new HashSet<string>();

                // Remover duplicatas e adicionar parâmetros únicos ao HashSet
                foreach (object parametro in lista_parametros)
                {
                    string parametroString1 = parametro.ToString();
                    string[] partes = parametroString1.Split(new string[] { "" }, StringSplitOptions.None);
                    foreach (string parte in partes)
                    {
                        parametrosUnicos.Add(parte);
                    }
                }

                List<string> variaveisComSeparacao = new List<string>();

                //Adiciona interrogação entre os paramentros
                foreach (string parametros in parametrosUnicos)
                {
                    variaveisComSeparacao.Add(parametros);

                }


                this.Close();
                this.Hide();

                Frm_ConfigMacro frm_ConfigMacro = new Frm_ConfigMacro(linhaVazia, nomeMacro, variaveisComSeparacao, projeto_excel, newMacro);
                frm_ConfigMacro.ShowDialog();

            }
            catch (Exception ex)
            {
                MessageBox.Show("Falha ao inserir a macro: " + ex.Message);
            }
        }
        private void btn_voltaMenu_Click(object sender, EventArgs e)
        {
            try
            {
                MessageBox.Show("Projeto Encerrado");

                this.Close();
                this.Hide();

                //Frm_Start ft1 = new Frm_Start();
                //ft1.ShowDialog();
            }
            catch (Exception ex)
            {
                MessageBox.Show("Falha: " + ex.Message);
            }
        }
        private void btn_ExcluirCircuito_Click(object sender, EventArgs e)
        {
            if (lstBox_Circuitos.SelectedIndex != -1)
            {
                var workbook = new XLWorkbook(projeto_excel);
                var worksheet = workbook.Worksheet(1);

                int indexLinhaList = lstBox_Circuitos.SelectedIndex;

                try
                {
                    worksheet.Row(indexLinhaList + 6).Delete();

                    workbook.Save();
                    workbook.Dispose();

                    ListBox_Circuitos();

                    MessageBox.Show("Circuito excluida com sucesso");

                }
                catch (Exception ex)
                {
                    MessageBox.Show($"Error: {ex.Message}");
                }
            }
            else
            {
                MessageBox.Show("Selecione um circuito");
            }
        }



        //Comando chamados em execuções

        //Lista as macros já inceridas no excel
        private void ListBox_Circuitos()
        {
            try
            {
                lstBox_Circuitos.Items.Clear();
                using (var workbook = new XLWorkbook(projeto_excel))
                {
                    var worksheet = workbook.Worksheets.First(); // Assumindo que é a primeira planilha

                    // Encontra a última célula na coluna A que contém dados
                    var lastCell = worksheet.Column("A").LastCellUsed();

                    // Verifica se há dados na coluna A
                    if (lastCell != null)
                    {
                        var range = worksheet.Range("A6:A" + lastCell.Address.RowNumber);

                        var values = range.CellsUsed().Select(cell => cell.Value).ToList();

                        foreach (var value in values)
                        {
                            string nome = value.ToString(); // Converte para string

                            if (!string.IsNullOrWhiteSpace(nome) && !nome.StartsWith("#"))
                            {
                                lstBox_Circuitos.Items.Add(nome);
                            }
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("Falha: " + ex.Message);
            }
        }

        //Informa a linha disponivel para manipulação dos dados da Macro
        private int LinhaDisponivel(string caminhoArquivo, string nomePlanilha, string coluna)
        {
            try
            {
                using (var workbook = new XLWorkbook(caminhoArquivo))
                {
                    var worksheet = workbook.Worksheet(nomePlanilha);

                    // Encontra a última célula preenchida na coluna especificada
                    var lastCell = worksheet.LastCellUsed().Address;
                    var lastRow = lastCell.RowNumber;

                    // Percorre as células da coluna especificada
                    for (int linha = 1; linha <= lastRow; linha++)
                    {
                        var celula = worksheet.Cell(linha, coluna);
                        if (string.IsNullOrWhiteSpace(celula.GetString()))
                        {
                            return linha;
                        }
                    }

                    // Se não houver células vazias, retorna a próxima linha disponível
                    return lastRow + 1;
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("Falha: " + ex.Message);
                return -1;
            }
        }

        public int linhaSelecionadanoList(System.Windows.Forms.ListBox list)
        {
            if(list.SelectedIndex != -1)
            {
                return list.SelectedIndex + 6;
            }
            else
            {
                return -1;
            }
        }

        public string nomeDaMacro()
        {
            string nomeMacro;
            try
            {
                if (lstBox_Circuitos.SelectedIndex != -1)
                {
                    return nomeMacro = lstBox_Circuitos.SelectedItem.ToString();
                }
                else
                {
          
                    return null;
                }
            }
            catch(Exception ex)
            {
                MessageBox.Show("Falha na cópia do nome: " + ex.Message);
                return null;
            }
        }

        private void btn_duplicaCircutos_Click(object sender, EventArgs e)
        {
            int linhaSelect = linhaSelecionadanoList(lstBox_Circuitos);

            if (linhaSelect != -1)
            {
                try
                {
                    using (var workbook = new XLWorkbook(projeto_excel))
                    {
                        var worksheet = workbook.Worksheets.First();

                        int ultimaLinha = worksheet.LastRowUsed().RowNumber();

                        var linhaSelecionada = worksheet.Row(linhaSelect);

                        IXLRow newRow = worksheet.Row(ultimaLinha + 1);

                        foreach(var cell in linhaSelecionada.Cells())
                        {
                            newRow.Cell(cell.Address.ColumnNumber).Value = cell.Value;
                        }
                        workbook.Save();
                        workbook.Dispose();

                        ListBox_Circuitos();

                        MessageBox.Show("Circuito Duplicado com sucesso");
                    }
                }
                catch (Exception ex)
                {
                    MessageBox.Show("Falha: " + ex.Message);
                }
            }
            else
            {
                MessageBox.Show("Nenhum circuito selecionada para duplicar");
            }
        }

        private void btn_EditarCircuito_Click(object sender, EventArgs e)
        {
            try
            {
                string nomeImporta = nomeDaMacro();
                int linhaImporta = linhaSelecionadanoList(lstBox_Circuitos);
                string caminhoImporta = projeto_excel;
                List<string> variaisVazias = new List<string>();

                if (nomeArquivo == null || linhaImporta == -1)
                {
                    MessageBox.Show("Linha não selecionada. Para poder Editar deve ter um Circuito selecionado!");
                }
                else
                {
                    this.Close();
                    this.Hide();

                    Frm_ConfigMacro frm = new Frm_ConfigMacro(linhaImporta, nomeImporta, variaisVazias, caminhoImporta, editMacro);
                    frm.ShowDialog();
                }
            }
            catch(Exception ex)
            {
                MessageBox.Show("Falha: " + ex.Message);
            }
        }

        //sair do problema do catch
        private int SelecionarMacro()
        {
            try
            {
                object Cod_macro;
                IEwDialogMacroSelectorX Macro_menu = aplicacao.getEwDialogMacroSelector(out erro);

                Macro_menu.show(out Cod_macro, out erro);
                int[] arrayInteiros = (int[])Cod_macro;
                return arrayInteiros[0];
            }
            catch
            {
                return -1;
            }
        }

        private void Frm_MenuExcel_Load(object sender, EventArgs e)
        {

        }

        private void lstBox_Circuitos_SelectedIndexChanged(object sender, EventArgs e)
        {

        }
    }
}