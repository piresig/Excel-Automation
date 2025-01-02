using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;
using ClosedXML.Excel;

namespace Automation_API.Comandos
{
    public class ClasseViewProjeto
    {
        public List<ProjetoInfos> LerDados(string nome_projeto)
        {
            List<ProjetoInfos> dados = new List<ProjetoInfos>();

            try
            {
                using (var workbook = new XLWorkbook(nome_projeto))
                {
                    var worksheet1 = workbook.Worksheets.Worksheet(1);
                    var worksheet2 = workbook.Worksheets.Worksheet(2);

                    var lastCellA = worksheet1.Column("A").LastCellUsed();
                    var lastCellD = worksheet1.Column("D").LastCellUsed();
                    var lastCellG = worksheet1.Column("G").LastCellUsed();

                    int maxRow = new[] { lastCellA?.Address.RowNumber ?? 0, lastCellD?.Address.RowNumber ?? 0, lastCellG?.Address.RowNumber ?? 0 }.Max();

                    for (int row = 6; row <= maxRow; row++)
                    {
                        string nomeMacro = worksheet1.Cell(row, 1).IsEmpty() ? "" : worksheet1.Cell(row, 1).GetValue<string>();
                        string descricaoMacro = worksheet2.Cell(row, 2).IsEmpty() ? "" : worksheet2.Cell(row, 2).GetValue<string>();
                        string IDDes = worksheet2.Cell(row, 3).IsEmpty() ? "" : worksheet2.Cell(row, 3).GetValue<string>();
                        int numLivro = worksheet1.Cell(row, 7).IsEmpty() ? 0 : worksheet1.Cell(row, 7).GetValue<int>();
                        string descricaoLivro = worksheet1.Cell(row, 8).IsEmpty() ? "" : worksheet1.Cell(row, 8).GetValue<string>();
                        int numPasta = worksheet1.Cell(row, 9).IsEmpty() ? 0 : worksheet1.Cell(row, 9).GetValue<int>();
                        string descricaoPasta = worksheet1.Cell(row, 10).IsEmpty() ? "" : worksheet1.Cell(row, 10).GetValue<string>();
                        int numFolha = worksheet1.Cell(row, 4).IsEmpty() ? 0 : worksheet1.Cell(row, 4).GetValue<int>();
                        string tipoFolha = worksheet1.Cell(row, 5).IsEmpty() ? "" : worksheet1.Cell(row, 5).GetValue<string>();
                        string descricaoFolha = worksheet1.Cell(row, 6).IsEmpty() ? "" : worksheet1.Cell(row, 6).GetValue<string>();


                        if (!string.IsNullOrWhiteSpace(nomeMacro) && !nomeMacro.StartsWith("#"))
                        {
                            dados.Add(new ProjetoInfos
                            {
                                NomeMacro = nomeMacro,
                                DescricaoMacro = descricaoMacro,
                                IdDescricaoMacro = IDDes,
                                NumLivro = numLivro,
                                DescricaoLivro = descricaoLivro,
                                NumPasta = numPasta,
                                DescricaoPasta = descricaoPasta,
                                NumFolha = numFolha,
                                TipoFolha = tipoFolha,
                                DescricaoFolha = descricaoFolha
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

        public void ExibirEstruturaProjeto(TabPage tbp_Projeto, string projeto)
        {
            TreeView treeViewProjeto = tbp_Projeto.Controls.OfType<TreeView>().FirstOrDefault();

            if (treeViewProjeto == null)
            {
                treeViewProjeto = new TreeView
                {
                    Dock = DockStyle.Fill
                };

                tbp_Projeto.Controls.Add(treeViewProjeto);
            }
            else
            {
                treeViewProjeto.Nodes.Clear();
            }

            var dados = LerDados(projeto);

            // Primeiro, agrupamos os itens com Livro e Pasta
            var livros = dados.GroupBy(d => new { d.NumLivro, d.DescricaoLivro });
            foreach (var livro in livros)
            {
                if (livro.Key.NumLivro != 0)
                {
                    TreeNode livroNode = new TreeNode($"Livro {livro.Key.NumLivro}: {livro.Key.DescricaoLivro}");
                    treeViewProjeto.Nodes.Add(livroNode);


                    // Agrupando por Pasta, mas permitindo itens sem Pasta serem diretamente agrupados no Livro
                    var pastas = livro.GroupBy(d => new { d.NumPasta, d.DescricaoPasta }).ToList();

                    // Se h ouverem pastas, agrupamos normalmente
                    foreach (var pasta in pastas)
                    {
                        if (pasta.Key.NumPasta != 0 && !string.IsNullOrEmpty(pasta.Key.DescricaoPasta))
                        {
                            TreeNode pastaNode = new TreeNode($"Pasta {pasta.Key.NumPasta}: {pasta.Key.DescricaoPasta}");
                            livroNode.Nodes.Add(pastaNode);

                            var folhas = pasta.GroupBy(d => new { d.NumFolha, d.TipoFolha, d.DescricaoFolha });
                            foreach (var folha in folhas)
                            {
                                TreeNode folhaNode = new TreeNode($"Folha {folha.Key.NumFolha}: {folha.Key.DescricaoFolha}");
                                pastaNode.Nodes.Add(folhaNode);

                                foreach (var macro in folha)
                                {
                                    TreeNode macroNode = new TreeNode($"{macro.NomeMacro} - {macro.DescricaoMacro} || ID:{macro.IdDescricaoMacro}");
                                    folhaNode.Nodes.Add(macroNode);
                                }
                            }
                        }
                        else if(pasta.Key.NumPasta == 0 && string.IsNullOrEmpty(pasta.Key.DescricaoPasta))
                        {
                            var folhas = pasta.GroupBy(d => new { d.NumFolha, d.TipoFolha, d.DescricaoFolha });
                            foreach (var folha in folhas)
                            {
                                TreeNode folhaNode = new TreeNode($"Folha {folha.Key.NumFolha}: {folha.Key.DescricaoFolha}");
                                livroNode.Nodes.Add(folhaNode);

                                foreach (var macro in folha)
                                {
                                    TreeNode macroNode = new TreeNode($"{macro.NomeMacro} - {macro.DescricaoMacro} || ID:{macro.IdDescricaoMacro}");
                                    folhaNode.Nodes.Add(macroNode);
                                }
                            }
                        }
                    }
                }
            }

            // Agora, vamos adicionar os itens sem Livro nem Pasta
            var itensSemLivroEPasta = dados.Where(d => d.NumLivro == 0 || string.IsNullOrEmpty(d.DescricaoLivro)).ToList();

            if (itensSemLivroEPasta.Any())
            {
                TreeNode semLivroEPastaNode = new TreeNode("Itens sem Livro e Pasta");
                treeViewProjeto.Nodes.Add(semLivroEPastaNode);

                var folhas = itensSemLivroEPasta.GroupBy(d => new { d.NumFolha, d.TipoFolha, d.DescricaoFolha });
                foreach (var folha in folhas)
                {
                    TreeNode folhaNode = new TreeNode($"Folha {folha.Key.NumFolha}: {folha.Key.DescricaoFolha}");
                    semLivroEPastaNode.Nodes.Add(folhaNode);

                    foreach (var macro in folha)
                    {
                        TreeNode macroNode = new TreeNode($"{macro.NomeMacro} - {macro.DescricaoMacro} || ID:{macro.IdDescricaoMacro}");
                        folhaNode.Nodes.Add(macroNode);
                    }
                }
            }
        }

    }

    public class ProjetoInfos
    {
        public string NomeMacro { get; set; }
        public string DescricaoMacro { get; set; }
        public int NumLivro { get; set; }
        public string DescricaoLivro { get; set; }
        public int NumPasta { get; set; }
        public string DescricaoPasta { get; set; }
        public int NumFolha { get; set; }
        public string TipoFolha { get; set; }
        public string DescricaoFolha { get; set; }
        public string IdDescricaoMacro { get; set; }
    }
}
