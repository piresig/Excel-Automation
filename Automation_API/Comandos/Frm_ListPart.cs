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

            LoadTreeView();
        }
        private void LoadTreeView()
        {
            TrabalhoBD BD = new TrabalhoBD(NomeServidor, UsuarioBD, SenhaBD);
            List<DataItem> dataList = BD.GetData();

            var categoriaGroups = new Dictionary<string, TreeNode>();

            foreach (var item in dataList)
            {
                if (!categoriaGroups.ContainsKey(item.Categoria))
                {
                    var categoryNode = new TreeNode(item.Categoria);
                    categoriaGroups[item.Categoria] = categoryNode;
                    treeView1.Nodes.Add(categoryNode);
                }

                var referenceNode = new TreeNode($"{item.Referencia} - {item.Fabricante} - {item.Descricao}");
                categoriaGroups[item.Categoria].Nodes.Add(referenceNode);
            }
        }

        
    }
}
