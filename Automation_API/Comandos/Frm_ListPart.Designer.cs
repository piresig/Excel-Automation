
using System.Windows.Forms;

namespace Automation_API.Comandos
{
    partial class Frm_ListPart
    {
        /// <summary>
        /// Required designer variable.
        /// </summary>
        private System.ComponentModel.IContainer components = null;
        private TreeView treeViewFolders;
        private ListView listViewComponents;
       // private TreeView treeViewComponents;



        /// <summary>
        /// Clean up any resources being used.
        /// </summary>
        /// <param name="disposing">true if managed resources should be disposed; otherwise, false.</param>
        protected override void Dispose(bool disposing)
        {
            if (disposing && (components != null))
            {
                components.Dispose();
            }
            base.Dispose(disposing);
        }

        #region Windows Form Designer generated code

        /// <summary>
        /// Required method for Designer support - do not modify
        /// the contents of this method with the code editor.
        /// </summary>
        private void InitializeComponent()
        {
            this.treeViewFolders = new System.Windows.Forms.TreeView();
            this.listViewComponents = new System.Windows.Forms.ListView();
            this.btn_Select = new System.Windows.Forms.Button();
            this.btn_Pesquisa = new System.Windows.Forms.Button();
            this.txtBox_Pesquisa = new System.Windows.Forms.TextBox();
            this.btn_voltar = new System.Windows.Forms.Button();
            this.SuspendLayout();
            // 
            // treeViewFolders
            // 
            this.treeViewFolders.Font = new System.Drawing.Font("Microsoft Sans Serif", 9.75F, System.Drawing.FontStyle.Bold, System.Drawing.GraphicsUnit.Point, ((byte)(0)));
            this.treeViewFolders.Location = new System.Drawing.Point(16, 47);
            this.treeViewFolders.Name = "treeViewFolders";
            this.treeViewFolders.Size = new System.Drawing.Size(250, 426);
            this.treeViewFolders.TabIndex = 0;
            this.treeViewFolders.AfterSelect += new System.Windows.Forms.TreeViewEventHandler(this.treeViewFolders_AfterSelect);
            // 
            // listViewComponents
            // 
            this.listViewComponents.HideSelection = false;
            this.listViewComponents.Location = new System.Drawing.Point(272, 47);
            this.listViewComponents.Name = "listViewComponents";
            this.listViewComponents.Size = new System.Drawing.Size(686, 426);
            this.listViewComponents.TabIndex = 1;
            this.listViewComponents.UseCompatibleStateImageBehavior = false;
            this.listViewComponents.View = System.Windows.Forms.View.Details;
            // 
            // btn_Select
            // 
            this.btn_Select.Location = new System.Drawing.Point(851, 489);
            this.btn_Select.Name = "btn_Select";
            this.btn_Select.Size = new System.Drawing.Size(107, 33);
            this.btn_Select.TabIndex = 2;
            this.btn_Select.Text = "Selecionar";
            this.btn_Select.UseVisualStyleBackColor = true;
            this.btn_Select.Click += new System.EventHandler(this.btn_Select_Click);
            // 
            // btn_Pesquisa
            // 
            this.btn_Pesquisa.Location = new System.Drawing.Point(883, 12);
            this.btn_Pesquisa.Name = "btn_Pesquisa";
            this.btn_Pesquisa.Size = new System.Drawing.Size(75, 23);
            this.btn_Pesquisa.TabIndex = 3;
            this.btn_Pesquisa.Text = "Pesquisar";
            this.btn_Pesquisa.UseVisualStyleBackColor = true;
            this.btn_Pesquisa.Click += new System.EventHandler(this.btn_Pesquisa_Click);
            // 
            // txtBox_Pesquisa
            // 
            this.txtBox_Pesquisa.Location = new System.Drawing.Point(686, 15);
            this.txtBox_Pesquisa.Name = "txtBox_Pesquisa";
            this.txtBox_Pesquisa.Size = new System.Drawing.Size(191, 20);
            this.txtBox_Pesquisa.TabIndex = 4;
            // 
            // btn_voltar
            // 
            this.btn_voltar.Location = new System.Drawing.Point(721, 489);
            this.btn_voltar.Name = "btn_voltar";
            this.btn_voltar.Size = new System.Drawing.Size(107, 33);
            this.btn_voltar.TabIndex = 5;
            this.btn_voltar.Text = "Voltar";
            this.btn_voltar.UseVisualStyleBackColor = true;
            this.btn_voltar.Click += new System.EventHandler(this.btn_voltar_Click);
            // 
            // Frm_ListPart
            // 
            this.AutoScaleDimensions = new System.Drawing.SizeF(6F, 13F);
            this.AutoScaleMode = System.Windows.Forms.AutoScaleMode.Font;
            this.BackColor = System.Drawing.SystemColors.ControlLight;
            this.ClientSize = new System.Drawing.Size(982, 534);
            this.ControlBox = false;
            this.Controls.Add(this.btn_voltar);
            this.Controls.Add(this.txtBox_Pesquisa);
            this.Controls.Add(this.btn_Pesquisa);
            this.Controls.Add(this.btn_Select);
            this.Controls.Add(this.treeViewFolders);
            this.Controls.Add(this.listViewComponents);
            this.FormBorderStyle = System.Windows.Forms.FormBorderStyle.FixedDialog;
            this.MaximizeBox = false;
            this.Name = "Frm_ListPart";
            this.Text = "Frm_ListPart";
            this.ResumeLayout(false);
            this.PerformLayout();

        }

        #endregion

        private Button btn_Select;
        private Button btn_Pesquisa;
        private TextBox txtBox_Pesquisa;
        private Button btn_voltar;
    }
}