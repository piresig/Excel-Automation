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
        string nameAD = "Adicionar";
        string editMacro = "Editar";
        public Metodos_Menu classeMenu;
        private PlanilhaGerenciador planilhaGerenciador;
        private TrabalhoBD BD;

        string NomeServidor;
        string UsuarioBD;
        string SenhaBD;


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
            planilhaGerenciador = new PlanilhaGerenciador(arquivo);
            DadosBanco();
            BD = new TrabalhoBD(NomeServidor, UsuarioBD, SenhaBD);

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
                //int linhaVazia = LinhaDisponivel(projeto_excel, nome_sheet, "A");
                int linhaVazia = planilhaGerenciador.linhaDisponivel(1);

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

                Frm_ConfigMacro frm_ConfigMacro = new Frm_ConfigMacro(linhaVazia, nomeMacro, variaveisComSeparacao, projeto_excel, nameAD);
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
            if (tbc_Menu.SelectedTab == tbp_Componente)
            {
                DataGridView dgvMacros = classeMenu.GetDataGridViewFromTabPage(tbp_Componente);

                int linhaSelect = classeMenu.validaLinhaSelecionada(dgvMacros);

                if (linhaSelect != -1)
                {
                    try
                    {
                        int linhaExcluiPlanilha = classeMenu.linhaRealTabela(linhaSelect);

                        planilhaGerenciador.ExcluirLinha(linhaExcluiPlanilha);

                        planilhaGerenciador.Salvar();

                        TabPage_Componente();

                        MessageBox.Show("Linha excluída com sucesso das duas planilhas.");

                    }
                    catch (Exception ex)
                    {
                        MessageBox.Show("Falha: " + ex.Message);
                    }
                }
                else
                {
                    MessageBox.Show("Selecione um circuito");
                }
            }
            else
            {
                MessageBox.Show("A aba de componente não está selecionada.");
            }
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
                        planilhaGerenciador.DuplicarLinha(linhaSelect, dgvMacros);

                        planilhaGerenciador.Salvar();

                        TabPage_Componente();

                        MessageBox.Show("Circuito Duplicado com sucesso nas duas planilhas.");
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
            if (tbc_Menu.SelectedTab == tbp_Componente)
            {
                DataGridView dgvMacros = classeMenu.GetDataGridViewFromTabPage(tbp_Componente);

                int linhaSelect = classeMenu.validaLinhaSelecionada(dgvMacros);

                if (linhaSelect != -1)
                {
                    try
                    {

                        int linhaImportante = classeMenu.linhaRealTabela(linhaSelect);
                        string nomeImporta = dgvMacros.Rows[linhaSelect].Cells[0].Value.ToString();

                        string caminhoImporta = projeto_excel;
                        List<string> variaisVazias = new List<string>();

                        this.Close();
                        this.Hide();

                        Frm_ConfigMacro frm = new Frm_ConfigMacro(linhaImportante, nomeImporta, variaisVazias, caminhoImporta, editMacro);
                        frm.ShowDialog();

                    }
                    catch (Exception ex)
                    {
                        MessageBox.Show("Falha: " + ex.Message);
                    }

                }
                else
                {
                    MessageBox.Show("Nenhum circuito selecionado para editar");
                }
            }
            else
            {
                MessageBox.Show("A aba de componente não está selecionada.");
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


        private void TabPage_Componente()
        {
            classeMenu.cabecalhoComponente(tbp_Componente, projeto_excel);
        }

        private void button1_Click(object sender, EventArgs e)
        {
            try
            {
                Frm_ListPart part = new Frm_ListPart(NomeServidor, UsuarioBD, SenhaBD);
                part.Show();
            }
            catch (Exception ex)
            {
                MessageBox.Show("Erro: " + ex.Message);
            }
        }

        private void DadosBanco()
        {
            IEwEnvironmentX ambiente = aplicacao.getEwEnvironment(out erro);
            NomeServidor = ambiente.getHostname(out erro);
            UsuarioBD = ambiente.getUserID(out erro);
            SenhaBD = ambiente.getPassword(out erro);
        }
    }

}
