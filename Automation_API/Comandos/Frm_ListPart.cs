using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;
using EwAPI;

namespace Automation_API.Comandos
{
    public partial class Frm_ListPart : Form
    {
        string NomeServidor;
        string UsuarioBD;
        string SenhaBD;
        ListViewItem seletor;
        List<Tuple<string, string>> selectedItems = new List<Tuple<string, string>>();
        private Metodos_CM CM_Metodo;
        string Nometxt;

        //objetos para uso da API do SWE
        public IEwInteropFactoryX factory;
        public IEwApplicationX aplicacao;
        EwErrorCode erro;

        public Frm_ListPart(Metodos_CM refencia, string name)
        {

            EwErrorCode erro = EwErrorCode.EW_UNDEFINED_ERROR;
            factory = new EwInteropFactoryX();
            aplicacao = factory.getEwApplication("4926A172437B649E1CC215D6820D10E279827EA6A735549D479F05A88D565E37DF1D32E499299E08E3D51521709C7EF7324C72764336DBEA61A6E0BD724B39", out erro);

            InitializeComponent();

            CM_Metodo = refencia;
            Nometxt = name;

            DadosBanco();
            ConfigureListView();
            LoadTreeViewFolders();

            this.Text = "Peças de Fabricante";       
            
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
                seletor = listViewComponents.SelectedItems[0];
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

            var allPaths = GetAllChildPaths(e.Node);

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

            paths.Add(GetFullPath(node));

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

        private void btn_Pesquisa_Click(object sender, EventArgs e)
        {
            string searchText = txtBox_Pesquisa.Text.ToLower();
            listViewComponents.Items.Clear();
            TrabalhoBD BD = new TrabalhoBD(NomeServidor, UsuarioBD, SenhaBD);
            List<DataItem> dataList = BD.GetData();

            var filteredItems = dataList.Where(item =>
                item.Referencia.ToLower().Contains(searchText) ||
                item.Fabricante.ToLower().Contains(searchText) ||
                item.Descricao.ToLower().Contains(searchText)).ToList();

            foreach (var item in filteredItems)
            {
                var listItem = new ListViewItem(new string[]
                {
            item.Referencia,
            item.Fabricante,
            item.Descricao
                });
                listViewComponents.Items.Add(listItem);
            }
        }

        private void btn_Select_Click(object sender, EventArgs e)
        {
            if (listViewComponents.SelectedItems.Count > 0)
            {
                foreach (ListViewItem item in listViewComponents.SelectedItems)
                {
                    string referencia = item.SubItems[0].Text;
                    string fabricante = item.SubItems[1].Text;
                    string métodoReferencia = alteraNome(Nometxt);
                    CM_Metodo.AtualizaTextBox(métodoReferencia, Nometxt, referencia, fabricante);
                }

                this.Close();
            }
            else
            {
                MessageBox.Show("Nenhuma peça selecionada");
            }
        }
        private void DadosBanco()
        {
            IEwEnvironmentX ambiente = aplicacao.getEwEnvironment(out erro);
            NomeServidor = ambiente.getHostname(out erro);
            UsuarioBD = ambiente.getUserID(out erro);
            SenhaBD = ambiente.getPassword(out erro);
        }

        private string alteraNome(string input)
        {
            string[] parts = input.Split('/');
            if (parts.Length > 1)
            {
                parts[0] = parts[0].Replace("FABRICANTE", "REFERENCIA");

                
                parts[1] = parts[1].Replace("Fabricante", "Referencia");

                return string.Join("/", parts);
            }
            else
            {
                return input.Replace("FABRICANTE", "REFERENCIA").Replace("Fabricante", "Referencia");
            }
        }

        private void btn_voltar_Click(object sender, EventArgs e)
        {
            DialogResult resultado = MessageBox.Show("Deseja voltar vem selecionar uma peça?", "Confirmação", MessageBoxButtons.YesNo, MessageBoxIcon.Question);

            if (resultado == DialogResult.Yes)
            {
                this.Close();
                this.Hide();
            }
        }
    }

}
