using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;
using ClosedXML.Excel;

namespace Automation_API.Comandos
{
    public partial class Frm_ConfigMacro : Form
    {
        int linha_planilha;
        string nomeMacro;
        List<string> parametrosVariaveis;
        //public string nome_sheet = "Sheet1";
        private string arquivoXLS;
        private XLWorkbook workbook;
        private IXLWorksheet worksheet;

        List<string> valoresCelulasPadroes;

        public Frm_ConfigMacro(int linha_planilha, string nomeMacro, List<string> parametrosVariaveis, string arquivoXLS)
        {
            InitializeComponent();
            this.linha_planilha = linha_planilha;
            this.nomeMacro = nomeMacro;

            //this.Text = "Linha: " + linha_planilha + " | Macro: " + nomeMacro;

            this.Text = nomeMacro;

            this.parametrosVariaveis = parametrosVariaveis;
            this.arquivoXLS = arquivoXLS;
            workbook = new XLWorkbook(arquivoXLS);
            worksheet = workbook.Worksheet(1);

            inserirVariaveis(parametrosVariaveis);
        }

        private void Frm_ConfigMacro_Load(object sender, EventArgs e)
        {
            //Pequisa Valores já inseridos
            CarregarValoresColunaD();
            CarregarValoresColunaG();
            CarregarValorColunaI();


            //Valores padrões do ComboBox
            cmBox_ListaFolha.Enabled = false;
            cmBox_ListaFolha.BackColor = Color.Gray;

            cmBox_ListaBook.Enabled = false;
            cmBox_ListaBook.BackColor = Color.Gray;

            cmBox_Folder.Enabled = false;
            cmBox_Folder.BackColor = Color.Gray;
        }

        private void button1_Click(object sender, EventArgs e)
        {
            this.Close();

        }

        //Metodos para só entrar Int
        private void txtBox_posicaoX_KeyPress(object sender, KeyPressEventArgs e)
        {
            if (!char.IsDigit(e.KeyChar) && !char.IsControl(e.KeyChar))
            {
                e.Handled = true;
            }
        }
        private void txtBox_PosicaoY_KeyPress(object sender, KeyPressEventArgs e)
        {
            if (!char.IsDigit(e.KeyChar) && !char.IsControl(e.KeyChar))
            {
                e.Handled = true;
            }
        }
        private void txtBox_MarkFolha_KeyPress(object sender, KeyPressEventArgs e)
        {
            if (!char.IsDigit(e.KeyChar) && !char.IsControl(e.KeyChar))
            {
                e.Handled = true;
            }
        }
        private void txtBox_TipoFolha_KeyPress(object sender, KeyPressEventArgs e)
        {
            if (!char.IsDigit(e.KeyChar) && !char.IsControl(e.KeyChar))
            {
                e.Handled = true;
            }
        }
        private void txtBox_Markbook_KeyPress(object sender, KeyPressEventArgs e)
        {
            if (!char.IsDigit(e.KeyChar) && !char.IsControl(e.KeyChar))
            {
                e.Handled = true;
            }
        }
        private void txtBox_Folder_KeyPress(object sender, KeyPressEventArgs e)
        {
            if (!char.IsDigit(e.KeyChar) && !char.IsControl(e.KeyChar))
            {
                e.Handled = true;
            }
        }

        //Metodos para aparecer a informação no listbox Info
        private void ajuste_txtListBoxVariavel(string ajuste, ListBox listBox)
        {
            //Ajuste de texto
            int maxWidth = 35;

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
                listBox.Items.Add(line);
            }
        }
        private void ajuste_txtListBox(string ajuste)
        {
            //Ajuste de texto
            int maxWidth = 35;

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
        private void txtBox_posicaoX_Enter(object sender, EventArgs e)
        {
            string textList = "A informação alocada na Posição X, define o ponto de incerção da Macro no Desenho em relação ao eixo X.";
            this.lstBox_infos.Items.Clear();

            ajuste_txtListBox(textList);
        }
        private void txtBox_PosicaoY_Enter(object sender, EventArgs e)
        {
            string textList = "A informação alocada na Posição Y, define o ponto de incerção da Macro no Desenho em relação ao eixo Y.";
            this.lstBox_infos.Items.Clear();

            ajuste_txtListBox(textList);
        }
        private void txtBox_MarkFolha_Enter(object sender, EventArgs e)
        {
            string textList = "A informação alocada na Marca da Folha, informa a qual folha será inserida a Macro";
            this.lstBox_infos.Items.Clear();

            ajuste_txtListBox(textList);
        }
        private void txtBox_TipoFolha_Enter(object sender, EventArgs e)
        {
            string textList = "A informação alocada no Tipo de Folha, indica qual tipo de folha será usada. São ela: " +
                "0 - Desenho Esquemático || \n1 - Desenho de Diarama de Linha || \n5 - Capa || \n9 - Desenho do Layout do Painel || \n12 - Desenho de Esquema Misto";
            this.lstBox_infos.Items.Clear();

            ajuste_txtListBox(textList);
        }
        private void txtBox_DsFolha_Enter(object sender, EventArgs e)
        {
            string textList = "O texto informado será colocado na Descrição da Folha";
            this.lstBox_infos.Items.Clear();

            ajuste_txtListBox(textList);
        }
        private void txtBox_Markbook_Enter(object sender, EventArgs e)
        {
            string textList = "A informação alocada na Marca do Livro, informa a qual Livro será inserida a Macro";
            this.lstBox_infos.Items.Clear();

            ajuste_txtListBox(textList);
        }
        private void txtBox_DsBook_Enter(object sender, EventArgs e)
        {
            string textList = "O texto informado será colocado na Descrição no Livro";
            this.lstBox_infos.Items.Clear();

            ajuste_txtListBox(textList);
        }
        private void txtBox_MarkFolder_Enter(object sender, EventArgs e)
        {
            string textList = "A informação alocada na Marca do Pasta, informa a qual Pasta será inserida a Macro";
            this.lstBox_infos.Items.Clear();

            ajuste_txtListBox(textList);
        }
        private void txtBox_DsFolder_Enter(object sender, EventArgs e)
        {
            string textList = "O texto informado será colocado na Descrição da Pasta";
            this.lstBox_infos.Items.Clear();

            ajuste_txtListBox(textList);
        }

        //Evento do checkBox Para o Posicionamento 
        private void ckBox_PosicaoPadrao_CheckedChanged(object sender, EventArgs e)
        {
            if (ckBox_PosicaoPadrao.Checked)
            {
                //Valor padrão aos Eixos X e Y
                txtBox_posicaoX.Text = "0";
                txtBox_PosicaoY.Text = "0";

                txtBox_posicaoX.Enabled = false;
                txtBox_PosicaoY.Enabled = false;

                txtBox_posicaoX.BackColor = Color.Gray;
                txtBox_PosicaoY.BackColor = Color.Gray;
            }
            else
            {
                //Libera novamente os valores

                txtBox_posicaoX.Text = "";
                txtBox_PosicaoY.Text = "";

                txtBox_posicaoX.Enabled = true;
                txtBox_PosicaoY.Enabled = true;

                txtBox_posicaoX.BackColor = Color.White;
                txtBox_PosicaoY.BackColor = Color.White;
            }
        }
        private void ckBox_FolhaExistente_CheckedChanged(object sender, EventArgs e)
        {
            if (ckBox_FolhaExistente.Checked)
            {
                txtBox_MarkFolha.Text = "";
                txtBox_TipoFolha.Text = "";
                txtBox_DsFolha.Text = "";

                txtBox_MarkFolha.Enabled = false;
                txtBox_TipoFolha.Enabled = false;
                txtBox_DsFolha.Enabled = false;
                cmBox_ListaFolha.Enabled = true;

                txtBox_MarkFolha.BackColor = Color.Gray;
                txtBox_TipoFolha.BackColor = Color.Gray;
                txtBox_DsFolha.BackColor = Color.Gray;
                cmBox_ListaFolha.BackColor = Color.White;
            }
            else
            {
                txtBox_MarkFolha.Enabled = true;
                txtBox_TipoFolha.Enabled = true;
                txtBox_DsFolha.Enabled = true;
                cmBox_ListaFolha.Enabled = false;

                txtBox_MarkFolha.BackColor = Color.White;
                txtBox_TipoFolha.BackColor = Color.White;
                txtBox_DsFolha.BackColor = Color.White;
                cmBox_ListaFolha.BackColor = Color.Gray;
            }
        }
        private void ckBox_Book_CheckedChanged(object sender, EventArgs e)
        {
            if (ckBox_Book.Checked)
            {
                txtBox_Markbook.Text = "";
                txtBox_DsBook.Text = "";

                txtBox_Markbook.Enabled = false;
                txtBox_DsBook.Enabled = false;
                cmBox_ListaBook.Enabled = true;

                txtBox_Markbook.BackColor = Color.Gray;
                txtBox_DsBook.BackColor = Color.Gray;
                cmBox_ListaBook.BackColor = Color.White;
            }
            else
            {
                txtBox_Markbook.Enabled = true;
                txtBox_DsBook.Enabled = true;
                cmBox_ListaBook.Enabled = false;

                txtBox_Markbook.BackColor = Color.White;
                txtBox_DsBook.BackColor = Color.White;
                cmBox_ListaBook.BackColor = Color.Gray;
            }
        }
        private void ckBox_FolderExiste_CheckedChanged(object sender, EventArgs e)
        {
            if (ckBox_FolderExiste.Checked)
            {
                txtBox_MarkFolder.Text = "";
                txtBox_DsFolder.Text = "";

                txtBox_MarkFolder.Enabled = false;
                txtBox_DsFolder.Enabled = false;
                cmBox_Folder.Enabled = true;

                txtBox_MarkFolder.BackColor = Color.Gray;
                txtBox_DsFolder.BackColor = Color.Gray;
                cmBox_Folder.BackColor = Color.White;
            }
            else
            {
                txtBox_MarkFolder.Enabled = true;
                txtBox_DsFolder.Enabled = true;
                cmBox_Folder.Enabled = false;

                txtBox_MarkFolder.BackColor = Color.White;
                txtBox_DsFolder.BackColor = Color.White;
                cmBox_Folder.BackColor = Color.Gray;
            }
        }

        //Operações com a tabela, para listgem
        private void CarregarValoresColunaD()
        {
            var colunaD = worksheet.Column("D").CellsUsed().Skip(5); // Pula as primeiras 5 linhas
            var valoresUnicos = colunaD.Select(c => c.Value.ToString()).Distinct();

            foreach (var valor in valoresUnicos)
            {
                cmBox_ListaFolha.Items.Add(valor);
            }
        }
        private void CarregarValoresColunaG()
        {
            var colunaG = worksheet.Column("G").CellsUsed().Skip(5); // Pula as primeiras 5 linhas
            var valoresUnicos = colunaG.Select(c => c.Value.ToString()).Distinct();

            foreach (var valor in valoresUnicos)
            {
                cmBox_ListaBook.Items.Add(valor);
            }
        }
        private void CarregarValorColunaI()
        {
            var colunaI = worksheet.Column("I").CellsUsed().Skip(5); // Pula as primeiras 5 linhas
            var valoresUnicos = colunaI.Select(c => c.Value.ToString()).Distinct();

            foreach (var valor in valoresUnicos)
            {
                cmBox_Folder.Items.Add(valor);
            }
        }


        //Adicionar informações na linha liberada do EXCEL
        private void btn_SalvarMacro_Click(object sender, EventArgs e)
        {
            if (Valida_Campos() == true)
            {
                listaDeInfos();
                AdicionaInfos();
            }
            else
            {
                MessageBox.Show("As Informações não serão colocadas até que seja preenchido os campos!");
            }

        }
        private Boolean Valida_Campos()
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
            List<string> listaValorPadrao = valoresCelulasPadroes;

            //adicionar na planilha
            try
            {
                worksheet.Cell(linhaPla, 1).Value = nomeMacro;
                int colunaPadrao = 2;
                int colunaVariavel = 15;
                foreach (string parametrosPadrao in listaValorPadrao)
                {
                    worksheet.Cell(linhaPla, colunaPadrao).Value = parametrosPadrao;
                    colunaPadrao++;
                }

                foreach (string parametrosVariavel in listaVariaveis)
                {
                    worksheet.Cell(linhaPla, colunaVariavel).Value = parametrosVariavel;
                    colunaVariavel++;
                }

                workbook.SaveAs(arquivoXLS);

                workbook.Dispose();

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
            int numPadrao = 9;
            valoresCelulasPadroes = new List<string>();

            for (int i = 1; i <= numPadrao; i++)
            {
                string pesquisaValor = "valor_" + i;
                string nomeCampo = null;
                nomeCampo = valorCampo(pesquisaValor);
                valoresCelulasPadroes.Add(nomeCampo);
            }
            //return valoresCelulas;
        }

        private string valorCampo(string nomeCampo)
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

        private List<string> ExtrairTextoDaVariavel()
        {
            List<string> textos = new List<string>();

            foreach (Control control in flp_variais.Controls)
            {
                foreach (Control subControl1 in control.Controls)
                {
                    if (subControl1 is Label)
                    {
                        textos.Add(((Label)subControl1).Text);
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
            else
            {
                //MessageBox.Show("Operação cancelada.");
            }
        }

        //Método para listar as variaveis no Forms
        private Boolean inserirVariaveis(List<string> parametrosVs)
        {

            if (parametrosVs == null || parametrosVs.Count == 0)
            {
                flp_variais.FlowDirection = FlowDirection.TopDown;
                Label label1 = new Label();
                label1.Text = "Essa Macro não possui variaveis atribuidas a ela";
                label1.Font = new Font(label1.Font.FontFamily, 10, FontStyle.Bold);
                label1.AutoSize = true;
                label1.Width = 150;
                label1.TextAlign = ContentAlignment.MiddleLeft;
                flp_variais.Controls.Add(label1);
                return false;
            }
            else
            {
                flp_variais.FlowDirection = FlowDirection.TopDown;
                flp_variais.AutoScroll = true;
                flp_variais.WrapContents = false;

                int flowLayoutWidth = flp_variais.ClientSize.Width;

                for (int i = 0; i < parametrosVs.Count; i++)
                {
                    // Criar e adicionar um Label com o texto do elemento par (count ímpar)
                    Label label = new Label();
                    label.Text = parametrosVs[i];
                    label.Font = new Font(label.Font.FontFamily, 10, FontStyle.Bold);
                    label.AutoSize = true;
                    label.Width = 170;
                    label.TextAlign = ContentAlignment.MiddleRight;

                    // Criar e adicionar uma TextBox com um ponto de interrogação como texto inicial
                    TextBox textBox = new TextBox();
                    textBox.Text = "?";
                    textBox.Font = new Font(textBox.Font.FontFamily, 10);
                    textBox.Width = 195;
                    textBox.Anchor = AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Top | AnchorStyles.Bottom;
                    textBox.ScrollBars = ScrollBars.Vertical;
                    textBox.Height = textBox.PreferredSize.Height;
                    textBox.AutoSize = false;
                    textBox.MinimumSize = new Size(flowLayoutWidth - 220, 25);
                    textBox.Margin = new Padding(0, 0, 0, -20);

                    textBox.Click += (sender, e) =>
                    {
                        this.lstBox_infos.Items.Clear();
                        string info = "Editando Varial:";
                        string pula = "\n";
                        lstBox_infos.Items.Add(info);
                        lstBox_infos.Items.Add(pula);
                        ajuste_txtListBoxVariavel(((TextBox)sender).Text, lstBox_infos);
                    };

                    // Criar um novo FlowLayoutPanel para cada par
                    FlowLayoutPanel panel = new FlowLayoutPanel();
                    panel.FlowDirection = FlowDirection.LeftToRight;
                    panel.Controls.Add(label);
                    panel.Controls.Add(textBox);
                    panel.Margin = new Padding(0, 0, 0, -40);

                    // Adicionar o Label e a TextBox ao FlowLayoutPanel principal
                    flp_variais.Controls.Add(panel);
                }
                return true;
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

    }
}
