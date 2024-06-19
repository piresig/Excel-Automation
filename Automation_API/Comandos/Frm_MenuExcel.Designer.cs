namespace Automation_API.Comandos
{
    partial class Frm_MenuExcel
    {
        /// <summary>
        /// Required designer variable.
        /// </summary>
        private System.ComponentModel.IContainer components = null;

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
            System.ComponentModel.ComponentResourceManager resources = new System.ComponentModel.ComponentResourceManager(typeof(Frm_MenuExcel));
            this.btn_voltaMenu = new System.Windows.Forms.Button();
            this.lstBox_Circuitos = new System.Windows.Forms.ListBox();
            this.lbl_Circuitos = new System.Windows.Forms.Label();
            this.btn_AdicionaMacro = new System.Windows.Forms.Button();
            this.btn_EditarCircuito = new System.Windows.Forms.Button();
            this.btn_ExcluirCircuito = new System.Windows.Forms.Button();
            this.btn_duplicaCircutos = new System.Windows.Forms.Button();
            this.tbc_Menu = new System.Windows.Forms.TabControl();
            this.tbp_Componente = new System.Windows.Forms.TabPage();
            this.tbp_Folhas = new System.Windows.Forms.TabPage();
            this.tbc_Menu.SuspendLayout();
            this.SuspendLayout();
            // 
            // btn_voltaMenu
            // 
            this.btn_voltaMenu.Location = new System.Drawing.Point(497, 548);
            this.btn_voltaMenu.Name = "btn_voltaMenu";
            this.btn_voltaMenu.Size = new System.Drawing.Size(147, 46);
            this.btn_voltaMenu.TabIndex = 0;
            this.btn_voltaMenu.Text = "Fechar Projeto";
            this.btn_voltaMenu.UseVisualStyleBackColor = true;
            this.btn_voltaMenu.Click += new System.EventHandler(this.btn_voltaMenu_Click);
            // 
            // lstBox_Circuitos
            // 
            this.lstBox_Circuitos.BackColor = System.Drawing.SystemColors.ScrollBar;
            this.lstBox_Circuitos.FormattingEnabled = true;
            this.lstBox_Circuitos.Location = new System.Drawing.Point(688, 46);
            this.lstBox_Circuitos.Name = "lstBox_Circuitos";
            this.lstBox_Circuitos.Size = new System.Drawing.Size(281, 238);
            this.lstBox_Circuitos.TabIndex = 1;
            this.lstBox_Circuitos.SelectedIndexChanged += new System.EventHandler(this.lstBox_Circuitos_SelectedIndexChanged);
            // 
            // lbl_Circuitos
            // 
            this.lbl_Circuitos.AutoSize = true;
            this.lbl_Circuitos.Font = new System.Drawing.Font("Nirmala UI", 12F, System.Drawing.FontStyle.Regular, System.Drawing.GraphicsUnit.Point, ((byte)(0)));
            this.lbl_Circuitos.Location = new System.Drawing.Point(690, 14);
            this.lbl_Circuitos.Name = "lbl_Circuitos";
            this.lbl_Circuitos.Size = new System.Drawing.Size(71, 21);
            this.lbl_Circuitos.TabIndex = 3;
            this.lbl_Circuitos.Text = "Circuitos";
            // 
            // btn_AdicionaMacro
            // 
            this.btn_AdicionaMacro.Location = new System.Drawing.Point(38, 548);
            this.btn_AdicionaMacro.Name = "btn_AdicionaMacro";
            this.btn_AdicionaMacro.Size = new System.Drawing.Size(147, 46);
            this.btn_AdicionaMacro.TabIndex = 6;
            this.btn_AdicionaMacro.Text = "Adicionar Macro";
            this.btn_AdicionaMacro.UseVisualStyleBackColor = true;
            this.btn_AdicionaMacro.Click += new System.EventHandler(this.btn_AdicionaMacro_Click);
            // 
            // btn_EditarCircuito
            // 
            this.btn_EditarCircuito.Location = new System.Drawing.Point(191, 548);
            this.btn_EditarCircuito.Name = "btn_EditarCircuito";
            this.btn_EditarCircuito.Size = new System.Drawing.Size(147, 46);
            this.btn_EditarCircuito.TabIndex = 7;
            this.btn_EditarCircuito.Text = "Editar Circuito";
            this.btn_EditarCircuito.UseVisualStyleBackColor = true;
            this.btn_EditarCircuito.Click += new System.EventHandler(this.btn_EditarCircuito_Click);
            // 
            // btn_ExcluirCircuito
            // 
            this.btn_ExcluirCircuito.Location = new System.Drawing.Point(344, 548);
            this.btn_ExcluirCircuito.Name = "btn_ExcluirCircuito";
            this.btn_ExcluirCircuito.Size = new System.Drawing.Size(147, 46);
            this.btn_ExcluirCircuito.TabIndex = 8;
            this.btn_ExcluirCircuito.Text = "Excluir Circuito";
            this.btn_ExcluirCircuito.UseVisualStyleBackColor = true;
            this.btn_ExcluirCircuito.Click += new System.EventHandler(this.btn_ExcluirCircuito_Click);
            // 
            // btn_duplicaCircutos
            // 
            this.btn_duplicaCircutos.Location = new System.Drawing.Point(837, 12);
            this.btn_duplicaCircutos.Name = "btn_duplicaCircutos";
            this.btn_duplicaCircutos.Size = new System.Drawing.Size(132, 23);
            this.btn_duplicaCircutos.TabIndex = 9;
            this.btn_duplicaCircutos.Text = "Duplicar Circuito";
            this.btn_duplicaCircutos.UseVisualStyleBackColor = true;
            this.btn_duplicaCircutos.Click += new System.EventHandler(this.btn_duplicaCircutos_Click);
            // 
            // tbc_Menu
            // 
            this.tbc_Menu.Controls.Add(this.tbp_Componente);
            this.tbc_Menu.Controls.Add(this.tbp_Folhas);
            this.tbc_Menu.Location = new System.Drawing.Point(20, 28);
            this.tbc_Menu.Name = "tbc_Menu";
            this.tbc_Menu.SelectedIndex = 0;
            this.tbc_Menu.Size = new System.Drawing.Size(623, 494);
            this.tbc_Menu.TabIndex = 10;
            // 
            // tbp_Componente
            // 
            this.tbp_Componente.Location = new System.Drawing.Point(4, 22);
            this.tbp_Componente.Name = "tbp_Componente";
            this.tbp_Componente.Padding = new System.Windows.Forms.Padding(3);
            this.tbp_Componente.Size = new System.Drawing.Size(615, 468);
            this.tbp_Componente.TabIndex = 0;
            this.tbp_Componente.Text = "Circuitos";
            this.tbp_Componente.UseVisualStyleBackColor = true;
            // 
            // tbp_Folhas
            // 
            this.tbp_Folhas.Location = new System.Drawing.Point(4, 22);
            this.tbp_Folhas.Name = "tbp_Folhas";
            this.tbp_Folhas.Padding = new System.Windows.Forms.Padding(3);
            this.tbp_Folhas.Size = new System.Drawing.Size(615, 468);
            this.tbp_Folhas.TabIndex = 1;
            this.tbp_Folhas.Text = "Folhas";
            this.tbp_Folhas.UseVisualStyleBackColor = true;
            // 
            // Frm_MenuExcel
            // 
            this.AutoScaleDimensions = new System.Drawing.SizeF(6F, 13F);
            this.AutoScaleMode = System.Windows.Forms.AutoScaleMode.Font;
            this.ClientSize = new System.Drawing.Size(1002, 640);
            this.ControlBox = false;
            this.Controls.Add(this.tbc_Menu);
            this.Controls.Add(this.btn_duplicaCircutos);
            this.Controls.Add(this.btn_ExcluirCircuito);
            this.Controls.Add(this.btn_EditarCircuito);
            this.Controls.Add(this.btn_AdicionaMacro);
            this.Controls.Add(this.lbl_Circuitos);
            this.Controls.Add(this.lstBox_Circuitos);
            this.Controls.Add(this.btn_voltaMenu);
            this.FormBorderStyle = System.Windows.Forms.FormBorderStyle.FixedSingle;
            this.Icon = ((System.Drawing.Icon)(resources.GetObject("$this.Icon")));
            this.MaximizeBox = false;
            this.Name = "Frm_MenuExcel";
            this.StartPosition = System.Windows.Forms.FormStartPosition.CenterScreen;
            this.Text = "Form1";
            this.Load += new System.EventHandler(this.Frm_MenuExcel_Load);
            this.tbc_Menu.ResumeLayout(false);
            this.ResumeLayout(false);
            this.PerformLayout();

        }

        #endregion

        private System.Windows.Forms.Button btn_voltaMenu;
        private System.Windows.Forms.ListBox lstBox_Circuitos;
        private System.Windows.Forms.Label lbl_Circuitos;
        private System.Windows.Forms.Button btn_AdicionaMacro;
        private System.Windows.Forms.Button btn_EditarCircuito;
        private System.Windows.Forms.Button btn_ExcluirCircuito;
        private System.Windows.Forms.Button btn_duplicaCircutos;
        private System.Windows.Forms.TabControl tbc_Menu;
        private System.Windows.Forms.TabPage tbp_Componente;
        private System.Windows.Forms.TabPage tbp_Folhas;
    }
}