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

        public void DuplicarLinha(int linhaSelect, DataGridView dgvMacros)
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

               return ultimaLinhaSheet +1;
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

      }
    }
