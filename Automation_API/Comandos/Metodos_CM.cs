using ClosedXML.Excel;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace Automation_API.Comandos
{
    public class Metodos_CM
    {

        private Dictionary<string, TextBox> textBoxMapping = new Dictionary<string, TextBox>();

        public Boolean inserirVariaveis (List<string> parametrosVs, FlowLayoutPanel flp_variais, string tipo)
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
            else if ((parametrosVs != null || parametrosVs.Count != 0) && tipo == "Adicionar")
            {
                flp_variais.FlowDirection = FlowDirection.TopDown;
                flp_variais.AutoScroll = true;
                flp_variais.WrapContents = false;

                int flowLayoutWidth = flp_variais.ClientSize.Width;

                for (int i = 0; i < parametrosVs.Count; i++)
                {
                    // Criar e adicionar um Label com o texto do elemento par (count ímpar)
                    Label label = new Label();
                    label.Name = parametrosVs[i];
                    label.Text = nomeTratado(parametrosVs[i]);
                    label.Font = new Font(label.Font.FontFamily, 10, FontStyle.Bold);
                    label.AutoSize = true;
                    label.Width = 170;
                    label.TextAlign = ContentAlignment.MiddleRight;

                    // Criar e adicionar uma TextBox com um ponto de interrogação como texto inicial
                    TextBox textBox = new TextBox();
                    textBox.Name = "txtBox_" + parametrosVs[i];
                    textBox.Text = "?";
                    textBox.Font = new Font(textBox.Font.FontFamily, 10);
                    textBox.Width = 195;
                    textBox.Anchor = AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Top | AnchorStyles.Bottom;
                    textBox.ScrollBars = ScrollBars.Vertical;
                    textBox.Height = textBox.PreferredSize.Height;
                    textBox.AutoSize = false;
                    textBox.MinimumSize = new Size(flowLayoutWidth - 220, 25);
                    textBox.Margin = new Padding(0, 0, 0, -20);

                    textBoxMapping[textBox.Name] = textBox;

                    // Criar um novo FlowLayoutPanel para cada par
                    FlowLayoutPanel panel = new FlowLayoutPanel();
                    panel.FlowDirection = FlowDirection.LeftToRight;
                    panel.Controls.Add(label);
                    panel.Controls.Add(textBox);
                    

                    if (ExtrairTipo(parametrosVs[i]) == "FABRICANTE")
                    {
                        Button button = new Button();
                        button.Text = "Pesquisar Peça";
                        button.Font = new Font(button.Font.FontFamily, 10);
                        button.AutoSize = true;
                        button.Click += (sender, e) =>
                        {
                            Frm_ListPart listPart = new Frm_ListPart(this, textBox.Name);
                             
                            listPart.ShowDialog();
                        };
                        panel.Controls.Add(button);
                    }
                    panel.Margin = new Padding(0, 0, 0, -40);
                    
                    flp_variais.Controls.Add(panel);

                }
               
            }

            else if ((parametrosVs != null || parametrosVs.Count != 0) && tipo == "Editar")
            {
                flp_variais.FlowDirection = FlowDirection.TopDown;
                flp_variais.AutoScroll = true;
                flp_variais.WrapContents = false;

                int flowLayoutWidth = flp_variais.ClientSize.Width;

                for (int i = 0; i < parametrosVs.Count; i++)
                {
                    Label label = new Label();
                    label.Name = parametrosVs[i];
                    label.Text = nomeTratado(parametrosVs[i]);
                    label.Font = new Font(label.Font.FontFamily, 10, FontStyle.Bold);
                    label.AutoSize = true;
                    label.Width = 170;
                    label.TextAlign = ContentAlignment.MiddleRight;
                    string nomeVr = parametrosVs[i];

                    i++;

                    TextBox textBox = new TextBox();
                    textBox.Name = "txtBox_" + nomeVr;
                    textBox.Text = parametrosVs[i];
                    textBox.Font = new Font(textBox.Font.FontFamily, 10);
                    textBox.Width = 195;
                    textBox.Anchor = AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Top | AnchorStyles.Bottom;
                    textBox.ScrollBars = ScrollBars.Vertical;
                    textBox.Height = textBox.PreferredSize.Height;
                    textBox.AutoSize = false;
                    textBox.MinimumSize = new Size(flowLayoutWidth - 220, 25);
                    textBox.Margin = new Padding(0, 0, 0, -20);

                    textBoxMapping[textBox.Name] = textBox;

                    FlowLayoutPanel panel = new FlowLayoutPanel();
                    panel.FlowDirection = FlowDirection.LeftToRight;
                    panel.Controls.Add(label);
                    panel.Controls.Add(textBox);
                    panel.Margin = new Padding(0, 0, 0, -40);

                    if (ExtrairTipo(nomeVr) == "FABRICANTE")
                    {
                        Button button = new Button();
                        button.Text = "Pesquisar Peça";
                        button.Font = new Font(button.Font.FontFamily, 10);
                        button.AutoSize = true;
                        button.Click += (sender, e) =>
                        {
                            Frm_ListPart listPart = new Frm_ListPart(this, textBox.Name);
                            listPart.ShowDialog();
                        };
                        panel.Controls.Add(button);
                    }

                    flp_variais.Controls.Add(panel);
                }
            }
                return true;
        }

        public List<string> dadosVariaveis(string caminhoDoArquivo, int numeroDaLinha, XLWorkbook workbook)
            {
                List<string> dados = new List<string>();

                using (var wb = new XLWorkbook(caminhoDoArquivo))
                {
                    var ws = workbook.Worksheet(1);

                    var linha = ws.Row(numeroDaLinha);
                    foreach (var celula in linha.CellsUsed(c => c.Address.ColumnNumber >= 15))
                    {
                        dados.Add(celula.Value.ToString());
                    }

                    if (dados == null || dados.Count == 0)
                    {
                        return null;
                    }
                    else
                    {
                        return dados;
                    }
                }
        }

        public void TextBox_KeyPress(object sender, KeyPressEventArgs e, int maxLength = -1)
        {
            TextBox textBox = sender as TextBox;

            if (!char.IsDigit(e.KeyChar) && !char.IsControl(e.KeyChar))
            {
                e.Handled = true;
            }
            else if (maxLength > 0 && textBox.Text.Length >= maxLength && e.KeyChar != (char)Keys.Back)
            {
                e.Handled = true;
            }
        }

        private string nomeTratado (string parametro)
        {
            string originalString = parametro;
            string[] parts = originalString.Split('/');
            string namePart = parts[0].Trim('%');
            string textPart = parts.Length > 1 ? parts[1].Trim('%') : originalString;

            return textPart;
        }
        public string ExtrairTipo(string parametro)
        {
         
            string limpo = parametro.Trim('%');

           
            string[] partes = limpo.Split(new[] { '_', '/' }, StringSplitOptions.RemoveEmptyEntries);

         
            return partes.Length > 0 ? partes[0] : string.Empty;
        }
        public void AtualizaTextBox(string txtReferencia, string txtFabricante, string valor1, string valor2)
        {
            if (textBoxMapping.TryGetValue(txtReferencia, out TextBox textBoxFabricante))
            {
                textBoxFabricante.Text = valor1;
            }

            if (textBoxMapping.TryGetValue(txtFabricante, out TextBox textBoxReferencia))
            {
                textBoxReferencia.Text = valor2;
            }
        }

    }

}

