using ClosedXML.Excel;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace Automation_API.Comandos
{
    public class ClassViewerComponentes
    {
        //Métodos para listar os circuitos no TabPage Componentes
        public List<Macroinfos> LerDados(string nome_projeto)
        {
            List<Macroinfos> dados = new List<Macroinfos>();

            try
            {
                using (var workbook = new XLWorkbook(nome_projeto))
                {
                    var worksheet = workbook.Worksheets.Worksheet(2);

                    var lastCellA = worksheet.Column("A").LastCellUsed();
                    var lastCellB = worksheet.Column("B").LastCellUsed();
                    var lastCellC = worksheet.Column("C").LastCellUsed();

                    int maxRow = new[] { lastCellA?.Address.RowNumber ?? 0, lastCellB?.Address.RowNumber ?? 0, lastCellC?.Address.RowNumber ?? 0 }.Max();

                    for (int row = 6; row <= maxRow; row++)
                    {
                        string nomeMacro = worksheet.Cell(row, 1).GetValue<string>();
                        string descricaoMacro = worksheet.Cell(row, 2).GetValue<string>();
                        string idMacro = worksheet.Cell(row, 3).GetValue<string>();

                        if (!string.IsNullOrWhiteSpace(nomeMacro) && !nomeMacro.StartsWith("#"))
                        {
                            dados.Add(new Macroinfos
                            {
                                NomeMacro = nomeMacro,
                                DescricaoMacro = descricaoMacro,
                                IDMacro = idMacro
                            });
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine("Falha: " + ex.Message);
            }

            return dados;
        }

        public void cabecalhoComponente(TabPage tbp_Componente, string projeto)
        {

            DataGridView dgvMacros = tbp_Componente.Controls.OfType<DataGridView>().FirstOrDefault();

            if (dgvMacros == null)
            {

                dgvMacros = new DataGridView
                {
                    ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.AutoSize,
                    Dock = DockStyle.Fill,
                    AllowUserToAddRows = false,
                    AllowUserToDeleteRows = false,
                    ReadOnly = true,
                    SelectionMode = DataGridViewSelectionMode.FullRowSelect,
                    MultiSelect = false,
                    RowHeadersVisible = false,
                    DefaultCellStyle = new DataGridViewCellStyle
                    {
                        Font = new Font("Arial", 9F, FontStyle.Regular)
                    },
                    ColumnHeadersDefaultCellStyle = new DataGridViewCellStyle
                    {
                        Font = new Font("Arial", 9F, FontStyle.Regular)
                    }
                };

                dgvMacros.Columns.Add("NomeMacro", "Nome Macro");
                dgvMacros.Columns.Add("DescricaoMacro", "Descrição Macro");
                dgvMacros.Columns.Add("IDMacro", "ID Macro");

                foreach (DataGridViewColumn column in dgvMacros.Columns)
                {
                    column.SortMode = DataGridViewColumnSortMode.NotSortable;
                }

                dgvMacros.Columns[0].AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
                dgvMacros.Columns[1].AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
                dgvMacros.Columns[2].AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;

                dgvMacros.KeyDown += DgvMacros_KeyDown;

                tbp_Componente.Controls.Add(dgvMacros);
            }
            else
            {
                dgvMacros.Rows.Clear();
            }

            var dados = LerDados(projeto);
            foreach (var dado in dados)
            {
                dgvMacros.Rows.Add(dado.NomeMacro, dado.DescricaoMacro, dado.IDMacro);
            }

            if (dgvMacros.Rows.Count > 0)
            {
                dgvMacros.Rows[0].Selected = false;
            }
        }

        public void FiltrarDados(TabPage tbp_Componente, string filtro)
        {
            DataGridView dgvMacros = tbp_Componente.Controls.OfType<DataGridView>().FirstOrDefault();
            if (dgvMacros != null)
            {
                foreach (DataGridViewRow row in dgvMacros.Rows)
                {
                    bool visivel = string.IsNullOrWhiteSpace(filtro) || row.Cells["IDMacro"].Value.ToString().Contains(filtro);
                    row.Visible = visivel;
                }
            }
        }

        private void DgvMacros_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Escape)
            {
                DataGridView dgv = sender as DataGridView;
                if (dgv != null)
                {
                    dgv.ClearSelection();
                    e.Handled = true;
                }
            }

        }

        //Método para tratar a seleção da duplicação do TabPage Componente

        public DataGridView GetDataGridViewFromTabPage(TabPage tabPage)
        {
            foreach (Control control in tabPage.Controls)
            {
                if (control is DataGridView dgv)
                {
                    return dgv;
                }
            }
            return null;
        }

        public int validaLinhaSelecionada(DataGridView dgv)
        {
            int selectedIndex = -1;

            if (dgv.SelectedRows.Count > 0)
            {

                DataGridViewRow selectedRow = dgv.SelectedRows[0];
                selectedIndex = selectedRow.Index;
            }

            return selectedIndex;
        }

        public int linhaRealTabela(int linha)
        {
            int selectedIndex = linha + 6;
            return selectedIndex;
        }
        public List<string> OrganizeParameters(List<string> parameters)
        {
        var organizedParameters = parameters
            .Select(p => new
            {
                Original = p,
                Parts = p.Trim('%').Split(new[] { '/' }, 2)
            })
            .Where(p => p.Parts.Length == 2)
            .Select(p => new
            {
                p.Original,
                FunctionItemOrder = p.Parts[0],
                Name = p.Parts[1],
                FunctionItemOrderParts = p.Parts[0].Split('_')
            })
            .Where(p => p.FunctionItemOrderParts.Length >= 3)
            .OrderBy(p => p.FunctionItemOrderParts[1]) // Item
            .ThenBy(p => p.FunctionItemOrderParts[2])  // Order
            .Select(p => p.Original)
            .ToList();

        return organizedParameters;
        }
    }


    public class Macroinfos
    {
        public string NomeMacro { get; set; }
        public string DescricaoMacro { get; set; }
        public string IDMacro { get; set; }
    }
}
