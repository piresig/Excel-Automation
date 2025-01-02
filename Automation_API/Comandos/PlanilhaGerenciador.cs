using ClosedXML.Excel;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace Automation_API.Comandos
{
    public class PlanilhaGerenciador : IDisposable
    {
        private XLWorkbook workbook { get; set; }
        public IXLWorksheet worksheet1 { get; set; }
        public IXLWorksheet worksheet2 { get; set; }
        private string projetoExcel;

        public PlanilhaGerenciador(string caminhoProjetoExcel)
        {
            projetoExcel = caminhoProjetoExcel;
            InicializarPlanilhas();
        }

        private void InicializarPlanilhas()
        {
            workbook = new XLWorkbook(projetoExcel);
            worksheet1 = workbook.Worksheets.Worksheet(1);
            worksheet2 = workbook.Worksheets.Worksheet(2);
        }

        public void ExcluirLinha(int linha)
        {
            worksheet1.Row(linha).Delete();
            worksheet2.Row(linha).Delete();
        }

        public void DuplicarLinha(int linhaSelect, DataGridView dgvMacros,int qntDuplica)
        {
            string valorOriginalStr = dgvMacros.Rows[linhaSelect].Cells[2].Value?.ToString() ?? "";

            for (int i = 1; i <= qntDuplica; i++)
            {
                int proximaLinhaSheet1 = linhaDisponivel(1);
                int proximaLinhaSheet2 = linhaDisponivel(2);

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

                    // Adiciona "+1", "+2", etc., à coluna C
                    if (col == 2) // Coluna C no índice zero-based é 2
                    {
                        newRowSheet2.Cell(col + 1).Value = $"{valorOriginalStr}+{i}"; // Mantém o valor original e concatena o incremento
                    }
                }
            }
        }

        public void Salvar()
        {
            workbook.Save();
        }

        public void Dispose()
        {
            if (workbook != null)
            {
                workbook.Dispose();
            }
        }

        public int linhaDisponivel(int sheet)
        {

            var wksheet = workbook.Worksheets.Worksheet(sheet);

            int ultimaLinhaSheet = Math.Max(wksheet.LastRowUsed().RowNumber(), 5);

            return ultimaLinhaSheet + 1;
        }

        public void salvaDadosSheet1(int linha, string macro, List<string> dadosPadrao, List<string> dadosVariais)
        {
            int colunaPadrao = 2;
            int colunaVariavel = 15;

            try
            {
                worksheet1.Cell(linha, 1).Value = macro;
                foreach (string parametrosPadrao in dadosPadrao)
                {
                    worksheet1.Cell(linha, colunaPadrao).Value = parametrosPadrao;
                    colunaPadrao++;
                }

                foreach (string parametrosVariavel in dadosVariais)
                {
                    worksheet1.Cell(linha, colunaVariavel).Value = parametrosVariavel;
                    colunaVariavel++;
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("Erro ao adicionar valores ao Excel: " + ex.Message);
            }
        }
        public void salvaDadosSheet2(int linha, string macro, List<string> dadosPadrao)
        {
            int colunaPadrao = 2;

            try
            {
                worksheet2.Cell(linha, 1).Value = macro;
                foreach (string parametrosPadrao in dadosPadrao)
                {
                    worksheet2.Cell(linha, colunaPadrao).Value = parametrosPadrao;
                    colunaPadrao++;
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("Erro ao adicionar valores ao Excel: " + ex.Message);
            }
        }

        //List de concatenação de Folha, Livro e Pasta
        public List<string> CarregarValoresColunaDEF()
        {
            var colunaD = worksheet1.Column("D").CellsUsed().Skip(5).ToList();

            List<string> valoresColunasDEF = new List<string>();

            foreach (var celulaD in colunaD)
            {
                var valorD = celulaD.Value.ToString() ?? "";

                // Obtém o valor correspondente na coluna E
                var celulaE = worksheet1.Cell(celulaD.Address.RowNumber, "E");
                var valorE = celulaE.Value.ToString() ?? "";

                // Obtém o valor correspondente na coluna F
                var celulaF = worksheet1.Cell(celulaD.Address.RowNumber, "F");
                var valorF = celulaF.Value.ToString() ?? "";

                // Concatena os valores de D, E e F
                string valorDEF = $"{valorD}-{valorE}-{valorF}";

                if (!valoresColunasDEF.Contains(valorDEF))
                {
                    valoresColunasDEF.Add(valorDEF);
                }
            }
            return valoresColunasDEF;
        }

        public List<string> CarregarValorColunaGH()
        {
            var colunaG = worksheet1.Column("G").CellsUsed().Skip(5).ToList();

            List<string> valoresColunasGH = new List<string>();

            foreach (var celulaG in colunaG)
            {
                var valorG = celulaG.Value.ToString() ?? "";

                var celulaH = worksheet1.Cell(celulaG.Address.RowNumber, "H");
                var valorH = celulaH.Value.ToString() ?? "";

                string valorGH = $"{valorG}-{valorH}";

                if (!valoresColunasGH.Contains(valorGH))
                {
                    valoresColunasGH.Add(valorGH);
                }
            }
            return valoresColunasGH;
        }

        public List<string> CarregarValorColunaIJ()
        {
            var colunaI = worksheet1.Column("I").CellsUsed().Skip(5).ToList();

            List<string> valoresColunasIJ = new List<string>();

            foreach (var celulaI in colunaI)
            {
                var valorI = celulaI.Value.ToString() ?? "";

                var celulaJ = worksheet1.Cell(celulaI.Address.RowNumber, "J");
                var valorJ = celulaJ.Value.ToString() ?? "";

                string valorIJ = $"{valorI}-{valorJ}";

                if (!valoresColunasIJ.Contains(valorIJ))
                {
                    valoresColunasIJ.Add(valorIJ);
                }
            }
            return valoresColunasIJ;
        }

        //Operações com a tabela, para listgem
        public void CarregarValoresColunaD(ComboBox listFolha)
        {
            var colunaD = worksheet1.Column("D").CellsUsed().Skip(5); // Pula as primeiras 5 linhas
            var valoresUnicos = colunaD.Select(c => c.Value.ToString()).Where(v => v != null).Distinct().OrderBy(v => v);

            foreach (var valor in valoresUnicos)
            {
                listFolha.Items.Add(valor);
            }
        }

        public void CarregarValoresColunaG(ComboBox listBook)
        {
            var colunaG = worksheet1.Column("G").CellsUsed().Skip(5); // Pula as primeiras 5 linhas
            var valoresUnicos = colunaG.Select(c => c.Value.ToString()).Where(v => v != null).Distinct().OrderBy(v => v);

            foreach (var valor in valoresUnicos)
            {
                listBook.Items.Add(valor);
            }
        }

        public void CarregarValorColunaI(ComboBox listPasta)
        {
            var colunaI = worksheet1.Column("I").CellsUsed().Skip(5); // Pula as primeiras 5 linhas
            var valoresUnicos = colunaI.Select(c => c.Value.ToString()).Where(v => v != null).Distinct().OrderBy(v => v);

            foreach (var valor in valoresUnicos)
            {
                listPasta.Items.Add(valor);
            }
        }
    }
}
