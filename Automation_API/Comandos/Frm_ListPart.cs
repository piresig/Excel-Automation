using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace Automation_API.Comandos
{
    public partial class Frm_ListPart : Form
    {
        string NomeServidor;
        string UsuarioBD;
        string SenhaBD;

        public Frm_ListPart(string NomeServidor, string UsuarioBD, string SenhaBD)
        {
            InitializeComponent();
            this.NomeServidor = NomeServidor;
            this.UsuarioBD = UsuarioBD;
            this.SenhaBD = SenhaBD;

            ConfigureListView();
            LoadTreeViewFolders();
        }

        private void ConfigureListView()
        {
            listViewComponents.View = View.Details;
            listViewComponents.FullRowSelect = true;
            listViewComponents.GridLines = true;
            listViewComponents.MultiSelect = false; 
            listViewComponents.Columns.Add("Referência", 150);
            listViewComponents.Columns.Add("Fabricante", 150);
            listViewComponents.Columns.Add("Descrição", 220);
            listViewComponents.SelectedIndexChanged += ListViewComponents_SelectedIndexChanged;
        }

        private void ListViewComponents_SelectedIndexChanged(object sender, EventArgs e)
        {
            if (listViewComponents.SelectedItems.Count > 0)
            {
                ListViewItem seletor = listViewComponents.SelectedItems[0];
                string referencia = seletor.SubItems[0].Text;
                string fabricante = seletor.SubItems[1].Text;
            }
        }

        private void LoadTreeViewFolders()
        {
            TrabalhoBD BD = new TrabalhoBD(NomeServidor, UsuarioBD, SenhaBD);
            List<DataItem> dataList = BD.GetData();

            var folders = dataList.GroupBy(item => item.Pastas_caminho).Select(group => new
            {
                Path = group.Key,
                Items = group.ToList()
            });

            foreach (var folder in folders)
            {
                var pathParts = folder.Path.Split('>');
                TreeNode parentNode = null;

                foreach (var part in pathParts)
                {
                    var trimmedPart = part.Trim();
                    TreeNode[] nodes = parentNode == null
                        ? treeViewFolders.Nodes.Find(trimmedPart, false)
                        : parentNode.Nodes.Find(trimmedPart, false);

                    if (nodes.Length == 0)
                    {
                        var newNode = new TreeNode(trimmedPart) { Name = trimmedPart };
                        if (parentNode == null)
                        {
                            treeViewFolders.Nodes.Add(newNode);
                        }
                        else
                        {
                            parentNode.Nodes.Add(newNode);
                        }
                        parentNode = newNode;
                    }
                    else
                    {
                        parentNode = nodes[0];
                    }
                }
            }
        }

        private void treeViewFolders_AfterSelect(object sender, TreeViewEventArgs e)
        {
            listViewComponents.Items.Clear();
            TrabalhoBD BD = new TrabalhoBD(NomeServidor, UsuarioBD, SenhaBD);
            List<DataItem> dataList = BD.GetData();

            
            var selectedPath = GetFullPath(e.Node);

            // Obter todos os caminhos filhos do nó selecionado
            var allPaths = GetAllChildPaths(e.Node);

            // Filtrar os itens que pertencem a qualquer dos caminhos obtidos
            var itemsInFolder = dataList.Where(item => allPaths.Contains(item.Pastas_caminho)).ToList();

            foreach (var item in itemsInFolder)
            {
                // Adicionar dados ao ListView
                var listItem = new ListViewItem(new string[]
                {
                    item.Referencia,
                    item.Fabricante,
                    item.Descricao
                });
                listViewComponents.Items.Add(listItem);
            }
        }

        private List<string> GetAllChildPaths(TreeNode node)
        {
            List<string> paths = new List<string>();

            // Adicionar o caminho do nó atual
            paths.Add(GetFullPath(node));

            // Adicionar caminhos dos filhos
            foreach (TreeNode childNode in node.Nodes)
            {
                paths.AddRange(GetAllChildPaths(childNode));
            }

            return paths;
        }

        private string GetFullPath(TreeNode node)
        {
            var parts = new List<string>();
            while (node != null)
            {
                parts.Insert(0, node.Text);
                node = node.Parent;
            }
            return string.Join(" > ", parts);
        }
    }

}
