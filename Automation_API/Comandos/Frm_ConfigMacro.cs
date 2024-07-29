using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using ClosedXML.Excel;

namespace Automation_API.Comandos
{
    public partial class Frm_ConfigMacro : Form
    {
        int linha_planilha;
        string nomeMacro;
        List<string> parametrosVariaveis;
        private string arquivoXLS;
        private XLWorkbook workbook;
        private IXLWorksheet worksheet;
        string tipo_status;

        List<string> valoresCelulasPadroesSheet1;
        List<string> valoresCelulasPadroesSheet2;
        public ClasseViewProjeto viewProjeto;

        private Metodos_CM detalhe;
        private PlanilhaGerenciador planilha_edita;

        public Frm_ConfigMacro(int linha_planilha, string nomeMacro, List<string> parametrosVariaveis, string arquivoXLS, string tipo)
        {
            InitializeComponent();
            this.linha_planilha = linha_planilha;
            this.nomeMacro = nomeMacro;

            detalhe = new Metodos_CM();
            planilha_edita = new PlanilhaGerenciador(arquivoXLS);
            viewProjeto = new ClasseViewProjeto();

            //this.Text = "Linha: " + linha_planilha + " | Macro: " + nomeMacro;

            this.Text = nomeMacro;
            this.tipo_status = tipo;
            this.parametrosVariaveis = parametrosVariaveis;
            this.arquivoXLS = arquivoXLS;
            workbook = new XLWorkbook(arquivoXLS);
           worksheet = workbook.Worksheet(1);

            dadosPadrao(linha_planilha);

            entradaDeDados();
            textExplicativoPadrao();

        }

        public bool disconnectFromEwApi()
        {
            return true;
        }

        private void Frm_ConfigMacro_Load(object sender, EventArgs e)
        {
            //Pequisa Valores já inseridos
            planilha_edita.CarregarValoresColunaD(cmBox_ListaFolha);
            planilha_edita.CarregarValoresColunaG(cmBox_ListaBook);
            planilha_edita.CarregarValorColunaI(cmBox_Folder);


            //Valores padrões do ComboBox
            cmBox_ListaFolha.Enabled = false;
            cmBox_ListaFolha.BackColor = Color.FromArgb(230, 230, 230);

            cmBox_ListaBook.Enabled = false;
            cmBox_ListaBook.BackColor = Color.FromArgb(230, 230, 230);

            cmBox_Folder.Enabled = false;
            cmBox_Folder.BackColor = Color.FromArgb(230, 230, 230);

            if (tipo_status == "Adicionar")
            {
                detalhe.inserirVariaveis(parametrosVariaveis, flp_variais, tipo_status);
                txtBox_TipoFolha.Text = "0";
            }
            else
            {
                List<string> parametrosVariaveis_Temp = new List<string>();
                parametrosVariaveis_Temp = detalhe.dadosVariaveis(arquivoXLS, linha_planilha, workbook);
                detalhe.inserirVariaveis(parametrosVariaveis_Temp, flp_variais, tipo_status);

            }

            viewProjeto.ExibirEstruturaProjeto(tbp_Folha, arquivoXLS);

        }


        private void entradaDeDados()
        {
            txtBox_posicaoX.KeyPress += (sender, e) => detalhe.TextBox_KeyPress(sender, e, 3);
            txtBox_PosicaoY.KeyPress += (sender, e) => detalhe.TextBox_KeyPress(sender, e, 3);
            txtBox_MarkFolha.KeyPress += (sender, e) => detalhe.TextBox_KeyPress(sender, e);
            txtBox_TipoFolha.KeyPress += (sender, e) => detalhe.TextBox_KeyPress(sender, e);
            txtBox_Markbook.KeyPress += (sender, e) => detalhe.TextBox_KeyPress(sender, e);
            txtBox_MarkFolder.KeyPress += (sender, e) => detalhe.TextBox_KeyPress(sender, e);
        }

        private void ajuste_txtListBox(string ajuste)
        {
            //Ajuste de texto
            int maxWidth = 45;

            List<string> lines = new List<string>();
            string[] words = ajuste.Split(' ');
            string currentLine = "";

            foreach (string word in words)
            {
                if ((currentLine + " " + word).Length > maxWidth)
                {
                    lines.Add(currentLine);
                    currentLine = "";
                }
                currentLine += (currentLine == "" ? "" : " ") + word;
            }
            if (currentLine != "")
            {
                lines.Add(currentLine);
            }

            foreach (string line in lines)
            {
                lstBox_infos.Items.Add(line);
            }
        }


        private void AjusteTextBoxEnter(string text)
        {
            this.lstBox_infos.Items.Clear();
            ajuste_txtListBox(text);
        }

        private void textExplicativoPadrao() { 
        txtBox_posicaoX.Enter += (sender, e) => AjusteTextBoxEnter("A informação alocada na Posição X, define o ponto de incerção da Macro no Desenho em relação ao eixo X.");
        txtBox_PosicaoY.Enter += (sender, e) => AjusteTextBoxEnter("A informação alocada na Posição Y, define o ponto de incerção da Macro no Desenho em relação ao eixo Y.");
        txtBox_MarkFolha.Enter += (sender, e) => AjusteTextBoxEnter("A informação alocada na Marca da Folha, informa a qual folha será inserida a Macro");
        txtBox_TipoFolha.Enter += (sender, e) => AjusteTextBoxEnter("A informação alocada no Tipo de Folha, indica qual tipo de folha será usada. São ela: 0 - Desenho Esquemático || \n1 - Desenho de Diarama de Linha || \n5 - Capa || \n9 - Desenho do Layout do Painel || \n12 - Desenho de Esquema Misto");
        txtBox_DsFolha.Enter += (sender, e) => AjusteTextBoxEnter("O texto informado será colocado na Descrição da Folha");
        txtBox_Markbook.Enter += (sender, e) => AjusteTextBoxEnter("A informação alocada na Marca do Livro, informa a qual Livro será inserida a Macro");
        txtBox_DsBook.Enter += (sender, e) => AjusteTextBoxEnter("O texto informado será colocado na Descrição no Livro");
        txtBox_MarkFolder.Enter += (sender, e) => AjusteTextBoxEnter("A informação alocada na Marca do Pasta, informa a qual Pasta será inserida a Macro");
        txtBox_DsFolder.Enter += (sender, e) => AjusteTextBoxEnter("O texto informado será colocado na Descrição da Pasta");
        txtb_IdMacro.Enter += (sender, e) => AjusteTextBoxEnter("O Identificador, serve para poder se localizar nos circuitos colocados na planilha");
        txtb_IndentificadorMacro.Enter += (sender, e) => AjusteTextBoxEnter("A Descrição, serve para poder se localizar nos circuitos colocados na planilha");
        }

        //Evento do checkBox para colocar informações Existentes;
        private void ckBox_PosicaoPadrao_CheckedChanged(object sender, EventArgs e)
        {
            if (ckBox_PosicaoPadrao.Checked)
            {
                //Valor padrão aos Eixos X e Y
                txtBox_posicaoX.Text = "0";
                txtBox_PosicaoY.Text = "0";

                txtBox_posicaoX.Enabled = false;
                txtBox_PosicaoY.Enabled = false;

                txtBox_posicaoX.BackColor = Color.FromArgb(230, 230, 230);
                txtBox_PosicaoY.BackColor = Color.FromArgb(230, 230, 230);

                txtBox_posicaoX.Font = new Font(txtBox_posicaoX.Font, FontStyle.Bold);
                txtBox_PosicaoY.Font = new Font(txtBox_PosicaoY.Font, FontStyle.Bold);
            }
            else
            {
                //Libera novamente os valores

                LimpaTextoPosicao();

                txtBox_posicaoX.Enabled = true;
                txtBox_PosicaoY.Enabled = true;

                txtBox_posicaoX.BackColor = Color.White;
                txtBox_PosicaoY.BackColor = Color.White;

                txtBox_posicaoX.Font = new Font(txtBox_posicaoX.Font, FontStyle.Regular);
                txtBox_PosicaoY.Font = new Font(txtBox_PosicaoY.Font, FontStyle.Regular);
            }
        }
        private void ckBox_FolhaExistente_CheckedChanged(object sender, EventArgs e)
        {
            if (ckBox_FolhaExistente.Checked)
            {
                LimpaTextosFolha();

                txtBox_MarkFolha.Enabled = false;
                txtBox_TipoFolha.Enabled = false;
                txtBox_DsFolha.Enabled = false;
                cmBox_ListaFolha.Enabled = true;

                txtBox_MarkFolha.BackColor = Color.FromArgb(230, 230, 230);
                txtBox_TipoFolha.BackColor = Color.FromArgb(230, 230, 230);
                txtBox_DsFolha.BackColor = Color.FromArgb(230, 230, 230);
                cmBox_ListaFolha.BackColor = Color.White;

                txtBox_MarkFolha.Font = new Font(txtBox_MarkFolha.Font, FontStyle.Bold);
                txtBox_TipoFolha.Font = new Font(txtBox_TipoFolha.Font, FontStyle.Bold);
                txtBox_DsFolha.Font = new Font(txtBox_DsFolha.Font, FontStyle.Bold);
            }
            else
            {
                cmBox_ListaFolha.SelectedIndex = -1;
                txtBox_MarkFolha.Enabled = true;
                txtBox_TipoFolha.Enabled = true;
                txtBox_DsFolha.Enabled = true;
                cmBox_ListaFolha.Enabled = false;

                txtBox_MarkFolha.BackColor = Color.White;
                txtBox_TipoFolha.BackColor = Color.White;
                txtBox_DsFolha.BackColor = Color.White;
                cmBox_ListaFolha.BackColor = Color.FromArgb(230, 230, 230);

                txtBox_MarkFolha.Font = new Font(txtBox_MarkFolha.Font, FontStyle.Regular);
                txtBox_TipoFolha.Font = new Font(txtBox_TipoFolha.Font, FontStyle.Regular);
                txtBox_DsFolha.Font = new Font(txtBox_DsFolha.Font, FontStyle.Regular);
            }
        }
        private void ckBox_Book_CheckedChanged(object sender, EventArgs e)
    {
            if (ckBox_Book.Checked)
            {

                LimpaTextosBook();

                txtBox_Markbook.Enabled = false;
                txtBox_DsBook.Enabled = false;
                cmBox_ListaBook.Enabled = true;

                txtBox_Markbook.BackColor = Color.FromArgb(230, 230, 230);
                txtBox_DsBook.BackColor = Color.FromArgb(230, 230, 230);
                cmBox_ListaBook.BackColor = Color.White;

                txtBox_Markbook.Font = new Font(txtBox_Markbook.Font, FontStyle.Bold);
                txtBox_DsBook.Font = new Font(txtBox_DsBook.Font, FontStyle.Bold);
            }
            else
            {
                cmBox_ListaBook.SelectedIndex = -1;
                txtBox_Markbook.Enabled = true;
                txtBox_DsBook.Enabled = true;
                cmBox_ListaBook.Enabled = false;

                txtBox_Markbook.BackColor = Color.White;
                txtBox_DsBook.BackColor = Color.White;
                cmBox_ListaBook.BackColor = Color.FromArgb(230, 230, 230);

                txtBox_Markbook.Font = new Font(txtBox_Markbook.Font, FontStyle.Regular);
                txtBox_DsBook.Font = new Font(txtBox_DsBook.Font, FontStyle.Regular);
            }
        }
        private void ckBox_FolderExiste_CheckedChanged(object sender, EventArgs e)
        {
            if (ckBox_FolderExiste.Checked)
            {

                LimpaTextoFolder();

                txtBox_MarkFolder.Enabled = false;
                txtBox_DsFolder.Enabled = false;
                cmBox_Folder.Enabled = true;

                txtBox_MarkFolder.BackColor = Color.FromArgb(230, 230, 230);
                txtBox_DsFolder.BackColor = Color.FromArgb(230, 230, 230);
                cmBox_Folder.BackColor = Color.White;

                txtBox_MarkFolder.Font = new Font(txtBox_MarkFolder.Font, FontStyle.Bold);
                txtBox_DsFolder.Font = new Font(txtBox_DsFolder.Font, FontStyle.Bold);
            }
            else
            {
                cmBox_Folder.SelectedIndex = -1;
                txtBox_MarkFolder.Enabled = true;
                txtBox_DsFolder.Enabled = true;
                cmBox_Folder.Enabled = false;

                txtBox_MarkFolder.BackColor = Color.White;
                txtBox_DsFolder.BackColor = Color.White;
                cmBox_Folder.BackColor = Color.FromArgb(230, 230, 230);

                txtBox_MarkFolder.Font = new Font(txtBox_MarkFolder.Font, FontStyle.Regular);
                txtBox_DsFolder.Font = new Font(txtBox_DsFolder.Font, FontStyle.Regular);
            }
        }

        //Evento quando altera o valor no comboBox
        private void cmBox_ListaFolha_SelectedIndexChanged(object sender, EventArgs e)
        {
            if (ckBox_FolhaExistente.Checked)
            {
                string selectedValue = cmBox_ListaFolha.SelectedItem?.ToString();

                if (!string.IsNullOrEmpty(selectedValue))
                {
                    List<string> valoresColunasDEF = planilha_edita.CarregarValoresColunaDEF();
                    
                    string valorSelecionado = valoresColunasDEF.FirstOrDefault(v => v.StartsWith(selectedValue));

                    if (valorSelecionado != null)
                    {
                        string[] valoresSeparados = valorSelecionado.Split('-');

                        if (valoresSeparados.Length >= 3)
                        {
                            // Preenche os TextBoxes com as informações separadas
                            txtBox_MarkFolha.Text = valoresSeparados[0].Trim();
                            txtBox_TipoFolha.Text = valoresSeparados[1].Trim();
                            txtBox_DsFolha.Text = valoresSeparados[2].Trim();
                        }
                        else
                        {
                            LimpaTextosFolha();
                        }
                    }
                    else
                    {
                        LimpaTextosFolha();
                    }
                }
            }
        }

        private void cmBox_ListaBook_SelectedIndexChanged(object sender, EventArgs e)
        {
            if (ckBox_Book.Checked)
            {
                string selectedValue = cmBox_ListaBook.SelectedItem?.ToString();

                if (!string.IsNullOrEmpty(selectedValue))
                {
                    List<string> valorColunasGH = planilha_edita.CarregarValorColunaGH();

                    string valorSelecionado = valorColunasGH.FirstOrDefault(v => v.StartsWith(selectedValue));
                    
                    if(valorSelecionado != null)
                    {
                        string[] valoresSeparados = valorSelecionado.Split('-');
                        
                        if(valoresSeparados.Length >= 2)
                        {
                            txtBox_Markbook.Text = valoresSeparados[0].Trim();
                            txtBox_DsBook.Text = valoresSeparados[1].Trim();
                        }
                        else
                        {
                            LimpaTextosBook();
                        }
                    }
                }
                else
                {
                    LimpaTextosBook();
                }
            }
        }

        private void cmBox_Folder_SelectedIndexChanged(object sender, EventArgs e)
        {
            if (ckBox_FolderExiste.Checked)
            {
                string selectedValue = cmBox_Folder.SelectedItem?.ToString();

                if (!string.IsNullOrEmpty(selectedValue))
                {
                    List<string> valorColunasIJ = planilha_edita.CarregarValorColunaIJ();

                    string valorSelecionado = valorColunasIJ.FirstOrDefault(v => v.StartsWith(selectedValue));

                    if (valorSelecionado != null)
                    {
                        string[] valoresSeparados = valorSelecionado.Split('-');

                        if (valoresSeparados.Length >= 2)
                        {
                            txtBox_MarkFolder.Text = valoresSeparados[0].Trim();
                            txtBox_DsFolder.Text = valoresSeparados[1].Trim();
                        }
                        else
                        {
                            LimpaTextoFolder();
                        }
                    }
                }
                else
                {
                    LimpaTextoFolder();
                }
            }
        }
        //Adicionar informações na linha liberada do EXCEL
        private void btn_SalvarMacro_Click(object sender, EventArgs e)
        {
            if (Valida_CamposPreenchidos() == true)
            {
                listaDeInfos();
                AdicionaInfos();
            }
            else
            {
                MessageBox.Show("As Informações não serão colocadas até que seja preenchido os campos!");
            }

        }
        private Boolean Valida_CamposPreenchidos()
        {
            if (txtBox_posicaoX.Text == "")
            {
                MessageBox.Show("Preencha o Campo: Posição X");
                return false;
            }
            else if (txtBox_PosicaoY.Text == "")
            {
                MessageBox.Show("Preencha o Campo: Posição Y");
                return false;
            }
            else if (txtBox_MarkFolha.Text == "" && !ckBox_FolhaExistente.Checked)
            {
                MessageBox.Show("Preencha o Campo: Marca da Folha");
                return false;
            }
            else if (txtBox_TipoFolha.Text == "" && !ckBox_FolhaExistente.Checked)
            {
                MessageBox.Show("Preencha o Campo: Tipo de Folha");
                return false;
            }
            else if (txtBox_DsFolha.Text == "" && !ckBox_FolhaExistente.Checked)
            {
                MessageBox.Show("Preencha o Campo: Descrição da Folha");
                return false;
            }
            else if (ckBox_FolhaExistente.Checked && cmBox_ListaFolha.Text == "")
            {
                MessageBox.Show("Escolha uma Folha existente");
                return false;
            }
            else if (txtb_IdMacro.Text == "")
            {
                MessageBox.Show("Preencha o ID da Macro");
                return false;
            }
            else if (txtb_IndentificadorMacro.Text == "")
            {
                MessageBox.Show("Preencha a Descrição do Circuito");
                return false;
            }
            else
            {
                return true;
            }
        }

        private void AdicionaInfos()
        {
            int linhaPla = this.linha_planilha;
            string titulo = this.nomeMacro;
            List<string> listaVariaveis = ExtrairTextoDaVariavel();
            List<string> listaValorPadraoSheet1 = valoresCelulasPadroesSheet1;
            List<string> listaValorPadraoSheet2 = valoresCelulasPadroesSheet2;

            //adicionar na planilha
            try
            {
                planilha_edita.salvaDadosSheet1(linhaPla, titulo, listaValorPadraoSheet1, listaVariaveis);
                planilha_edita.salvaDadosSheet2(linhaPla, titulo, listaValorPadraoSheet2);
                planilha_edita.Salvar();

                this.Close();
                this.Hide();

                Frm_MenuExcel newFrm_MenuExcel = new Frm_MenuExcel(arquivoXLS);
                newFrm_MenuExcel.ShowDialog();
            }
            catch (Exception ex)
            {
                MessageBox.Show("Erro ao adicionar valores ao Excel: " + ex.Message);
            }
        }

        private void listaDeInfos()
        {
            int numPadraoSheet1 = 9;
            int numPadraoSheet2 = 2;
            valoresCelulasPadroesSheet1 = new List<string>();
            valoresCelulasPadroesSheet2 = new List<string>();

            for (int i = 1; i <= numPadraoSheet1; i++)
            {
                string pesquisaValor = "valor_" + i;
                string nomeCampo = null;
                nomeCampo = valorCampoSheet1(pesquisaValor);
                valoresCelulasPadroesSheet1.Add(nomeCampo);
            }
            for (int i = 1; i <= numPadraoSheet2; i++)
            {
                string pesquisaValor = "valor_" + i;
                string nomeCampo = null;
                nomeCampo = valorCampoSheet2(pesquisaValor);
                valoresCelulasPadroesSheet2.Add(nomeCampo);
            }
        }

        private string valorCampoSheet1(string nomeCampo)
        {
            switch (nomeCampo)
            {
                case "valor_1":
                    return txtBox_posicaoX.Text;
                case "valor_2":
                    return txtBox_PosicaoY.Text;
                case "valor_3":
                    if (ckBox_FolhaExistente.Checked)
                    {
                        return cmBox_ListaFolha.Text;
                    }
                    else
                    {
                        return txtBox_MarkFolha.Text;
                    }
                case "valor_4":
                    return txtBox_TipoFolha.Text;
                case "valor_5":
                    return txtBox_DsFolha.Text;
                case "valor_6":
                    if (ckBox_Book.Checked)
                    {
                        return cmBox_ListaBook.Text;
                    }
                    else
                    {
                        return txtBox_Markbook.Text;
                    }
                case "valor_7":
                    return txtBox_DsBook.Text;
                case "valor_8":
                    if (ckBox_FolderExiste.Checked)
                    {
                        return cmBox_Folder.Text;
                    }
                    else
                    {
                        return txtBox_MarkFolder.Text;
                    }
                case "valor_9":
                    return txtBox_DsFolder.Text;
                default:
                    return "";
            }
        }
        private string valorCampoSheet2(string nomeCampo)
        {
            switch (nomeCampo)
            {
                case "valor_1":
                    return txtb_IndentificadorMacro.Text;
                case "valor_2":
                    return txtb_IdMacro.Text;
                default:
                    return "";
            }
        }


        private List<string> ExtrairTextoDaVariavel()
        {
            List<string> textos = new List<string>();

            foreach (Control control in flp_variais.Controls)
            {
                foreach (Control subControl1 in control.Controls)
                {
                    if (subControl1 is Label)
                    {
                        textos.Add(((Label)subControl1).Name);
                    }
                    else if (subControl1 is TextBox)
                    {
                        textos.Add(((TextBox)subControl1).Text);
                    }
                }
            }
            return textos;
        }

        //Comando Volta s/ salvar
        private void btn_VoltaSSalvar_Click(object sender, EventArgs e)
        {
            DialogResult resultado = MessageBox.Show("Deseja executar o comando?\nAs informações não serão salvas!", "Confirmação", MessageBoxButtons.YesNo, MessageBoxIcon.Question);

            if (resultado == DialogResult.Yes)
            {
                this.Close();
                this.Hide();

                Frm_MenuExcel newFrm_MenuExcel = new Frm_MenuExcel(arquivoXLS);
                newFrm_MenuExcel.ShowDialog();
            }
            else
            {
                MessageBox.Show("Operação cancelada.");
            }
        }
       
        //Botão vai limpar todos os valores incerridos
        private void btn_LimpaInfo_Click(object sender, EventArgs e)
        {

            DialogResult resultado = MessageBox.Show("Deseja executar o comando?\nAs informações serão limpas!", "Confirmação", MessageBoxButtons.YesNo, MessageBoxIcon.Question);

            if (resultado == DialogResult.Yes)
            {
                this.lstBox_infos.Items.Clear();

                limpaDadoPadrao();
                limpaDadoVariavel();

            }
        }

        //Limpeza das informações nos TextBox
        private void limpaDadoPadrao()
        {
            foreach (Control control in this.Controls)
            {

                if (control is CheckBox)
                {
                    CheckBox checkBox = (CheckBox)control;
                    checkBox.Checked = false;
                }

                else if (control is TextBox)
                {
                    TextBox textBox = (TextBox)control;
                    textBox.Text = "";
                }
            }
        }

        private void limpaDadoVariavel()
        {
            
            foreach (Control control in flp_variais.Controls)
            {
                
                if (control is TextBox)
                {
                    TextBox textBox = (TextBox)control;
                    textBox.Text = "";
                }
                
                else if (control is FlowLayoutPanel)
                {
                    FlowLayoutPanel innerPanel = (FlowLayoutPanel)control;
                    foreach (Control innerControl in innerPanel.Controls)
                    {
                        if (innerControl is TextBox)
                        {
                            TextBox innerTextBox = (TextBox)innerControl;
                            innerTextBox.Text = "";
                        }
                    }
                }
            }
        }

        private void LimpaTextosFolha()
        {
            txtBox_MarkFolha.Text = "";
            txtBox_TipoFolha.Text = "";
            txtBox_DsFolha.Text = "";
        }

        private void LimpaTextosBook()
        {
            txtBox_Markbook.Text = "";
            txtBox_DsBook.Text = "";
        }

        private void LimpaTextoFolder()
        {
            txtBox_MarkFolder.Text = "";
            txtBox_DsFolder.Text = "";
        }

        private void LimpaTextoPosicao()
        {
            txtBox_posicaoX.Text = "";
            txtBox_PosicaoY.Text = "";
        }

        
        private Boolean dadosPadrao(int numeroDaLinha)
        {
            int linhaPlanilha = numeroDaLinha;
                if (linhaPlanilha > 5)
                {
                    txtBox_posicaoX.Text = planilha_edita.worksheet1.Cell(linhaPlanilha, "B").GetString();
                    txtBox_PosicaoY.Text = planilha_edita.worksheet1.Cell(linhaPlanilha, "C").GetString();
                    txtBox_MarkFolha.Text = planilha_edita.worksheet1.Cell(linhaPlanilha, "D").GetString();
                    txtBox_TipoFolha.Text = planilha_edita.worksheet1.Cell(linhaPlanilha, "E").GetString();
                    txtBox_DsFolha.Text = planilha_edita.worksheet1.Cell(linhaPlanilha, "F").GetString();
                    txtBox_Markbook.Text = planilha_edita.worksheet1.Cell(linhaPlanilha, "G").GetString();
                    txtBox_DsBook.Text = planilha_edita.worksheet1.Cell(linhaPlanilha, "H").GetString();
                    txtBox_MarkFolder.Text = planilha_edita.worksheet1.Cell(linhaPlanilha, "I").GetString();
                    txtBox_DsFolder.Text = planilha_edita.worksheet1.Cell(linhaPlanilha, "J").GetString();
                    txtb_IdMacro.Text = planilha_edita.worksheet2.Cell(linhaPlanilha, "C").GetString();
                    txtb_IndentificadorMacro.Text = planilha_edita.worksheet2.Cell(linhaPlanilha, "B").GetString();

                    return true;
                }
                else
                {
                    MessageBox.Show("Erro ao carregar as informações padrões");
                    return false;
                }
            
        }
    }
}
