using ClosedXML.Excel;
using EwAPI;
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows.Forms;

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
        public Metodos_Menu classeMenu;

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

            classeMenu = new Metodos_Menu();

            TabPage_Componente();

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
            if(tbc_Menu.SelectedTab == tbp_Componente)
            {
                DataGridView dgvMacros = classeMenu.GetDataGridViewFromTabPage(tbp_Componente);

                int linhaSelect = classeMenu.validaLinhaSelecionada(dgvMacros);
            }
            else 
            {
                MessageBox.Show("A aba de componente não está selecionada.");
            }
        }

        private void TabPage_Componente()
        {
            classeMenu.cabecalhoComponente(tbp_Componente,projeto_excel);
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

        public string nomeDaMacro()
        {
            //string nomeMacro;
            //try
            //{
            //    if (lstBox_Circuitos.SelectedIndex != -1)
            //    {
            //        return nomeMacro = lstBox_Circuitos.SelectedItem.ToString();
            //    }
            //    else
            //    {

            //        return null;
            //    }
            //}
            //catch(Exception ex)
            //{
            //    MessageBox.Show("Falha na cópia do nome: " + ex.Message);
            //    return null;
            //}
            return null;
        }

        private void btn_duplicaCircutos_Click(object sender, EventArgs e)
        {
            if (tbc_Menu.SelectedTab == tbp_Componente)
            {
                DataGridView dgvMacros = classeMenu.GetDataGridViewFromTabPage(tbp_Componente);

                int linhaSelect = classeMenu.validaLinhaSelecionada(dgvMacros);

                    if (linhaSelect != -1)
                    {
                        try
                        {
                            using (var workbook = new XLWorkbook(projeto_excel))
                            {
                                var worksheet1 = workbook.Worksheets.Worksheet(1);
                                var worksheet2 = workbook.Worksheets.Worksheet(2);

                                int proximaLinhaSheet1 = worksheet1.LastRowUsed().RowNumber() + 1;

                                int ultimaLinhaSheet2 = Math.Max(worksheet2.LastRowUsed().RowNumber(), 5);
                                int proximaLinhaSheet2 = ultimaLinhaSheet2 + 1;

                                IXLRow linhaSheet1 = worksheet1.Row(linhaSelect + 6);
                                DataGridViewRow linhaSelecionada = dgvMacros.Rows[linhaSelect];

                                IXLRow newRowSheet1 = worksheet1.Row(proximaLinhaSheet1);
                                for (int col = 1; col <= linhaSheet1.CellCount(); col++)
                                {
                                    string cellValue = linhaSheet1.Cell(col).Value.ToString() ?? "";
                                    newRowSheet1.Cell(col).Value = cellValue;
                                }

                                IXLRow newRowSheet2 = worksheet2.Row(proximaLinhaSheet2);
                                for (int col = 0; col < dgvMacros.ColumnCount; col++)
                                {
                                    string cellValue = linhaSelecionada.Cells[col].Value?.ToString() ?? "";
                                    newRowSheet2.Cell(col + 1).Value = cellValue; 
                                }

                                workbook.Save();
                                workbook.Dispose();

                                TabPage_Componente(); 

                                MessageBox.Show("Circuito Duplicado com sucesso nas duas planilhas.");
                            }
                        }
                        catch (Exception ex)
                        {
                            MessageBox.Show("Falha: " + ex.Message);
                        }
                    }
                    else
                    {
                        MessageBox.Show("Nenhum circuito selecionado para duplicar");
                    }  
            }
            else
            {
                MessageBox.Show("A aba de componente não está selecionada.");
            }
        }


        private void btn_EditarCircuito_Click(object sender, EventArgs e)
        {
            //try
            //{
            //    string nomeImporta = nomeDaMacro();
            //    int linhaImporta = linhaSelecionadanoList(lstBox_Circuitos);
            //    string caminhoImporta = projeto_excel;
            //    List<string> variaisVazias = new List<string>();

            //    if (nomeArquivo == null || linhaImporta == -1)
            //    {
            //        MessageBox.Show("Linha não selecionada. Para poder Editar deve ter um Circuito selecionado!");
            //    }
            //    else
            //    {
            //        this.Close();
            //        this.Hide();

            //        Frm_ConfigMacro frm = new Frm_ConfigMacro(linhaImporta, nomeImporta, variaisVazias, caminhoImporta, editMacro);
            //        frm.ShowDialog();
            //    }
            //}
            //catch(Exception ex)
            //{
            //    MessageBox.Show("Falha: " + ex.Message);
            //}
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

      
    }
}