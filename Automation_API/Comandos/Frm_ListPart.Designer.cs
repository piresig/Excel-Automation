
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
            // Frm_ListPart
            // 
            this.AutoScaleDimensions = new System.Drawing.SizeF(6F, 13F);
            this.AutoScaleMode = System.Windows.Forms.AutoScaleMode.Font;
            this.BackColor = System.Drawing.SystemColors.ControlLight;
            this.ClientSize = new System.Drawing.Size(982, 534);
            this.Controls.Add(this.treeViewFolders);
            this.Controls.Add(this.listViewComponents);
            this.Name = "Frm_ListPart";
            this.Text = "Frm_ListPart";
            this.ResumeLayout(false);

        }

        #endregion
    }
}