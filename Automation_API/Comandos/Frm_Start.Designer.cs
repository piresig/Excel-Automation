namespace Automation_API.Comandos
{
    partial class Frm_Start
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
            System.ComponentModel.ComponentResourceManager resources = new System.ComponentModel.ComponentResourceManager(typeof(Frm_Start));
            this.btn_voltar = new System.Windows.Forms.Button();
            this.btn_criar = new System.Windows.Forms.Button();
            this.btn_abrir = new System.Windows.Forms.Button();
            this.btn_importar = new System.Windows.Forms.Button();
            this.lbl_by = new System.Windows.Forms.Label();
            this.pctBox_SKA = new System.Windows.Forms.PictureBox();
            this.lbl_Titulo = new System.Windows.Forms.Label();
            this.lbl_subtitulo = new System.Windows.Forms.Label();
            ((System.ComponentModel.ISupportInitialize)(this.pctBox_SKA)).BeginInit();
            this.SuspendLayout();
            // 
            // btn_voltar
            // 
            this.btn_voltar.Location = new System.Drawing.Point(713, 415);
            this.btn_voltar.Name = "btn_voltar";
            this.btn_voltar.Size = new System.Drawing.Size(75, 23);
            this.btn_voltar.TabIndex = 0;
            this.btn_voltar.Text = "Sair";
            this.btn_voltar.UseVisualStyleBackColor = true;
            this.btn_voltar.Click += new System.EventHandler(this.btn_voltar_Click);
            // 
            // btn_criar
            // 
            this.btn_criar.BackColor = System.Drawing.SystemColors.ButtonHighlight;
            this.btn_criar.FlatAppearance.BorderColor = System.Drawing.Color.White;
            this.btn_criar.Font = new System.Drawing.Font("Microsoft Sans Serif", 18F, System.Drawing.FontStyle.Regular, System.Drawing.GraphicsUnit.Point, ((byte)(0)));
            this.btn_criar.ImageAlign = System.Drawing.ContentAlignment.MiddleRight;
            this.btn_criar.Location = new System.Drawing.Point(55, 50);
            this.btn_criar.Name = "btn_criar";
            this.btn_criar.Size = new System.Drawing.Size(131, 45);
            this.btn_criar.TabIndex = 2;
            this.btn_criar.Text = "Criar";
            this.btn_criar.UseVisualStyleBackColor = false;
            this.btn_criar.Click += new System.EventHandler(this.btn_criar_Click);
            // 
            // btn_abrir
            // 
            this.btn_abrir.FlatAppearance.BorderColor = System.Drawing.Color.White;
            this.btn_abrir.Font = new System.Drawing.Font("Microsoft Sans Serif", 18F, System.Drawing.FontStyle.Regular, System.Drawing.GraphicsUnit.Point, ((byte)(0)));
            this.btn_abrir.ImageAlign = System.Drawing.ContentAlignment.MiddleRight;
            this.btn_abrir.Location = new System.Drawing.Point(55, 162);
            this.btn_abrir.Name = "btn_abrir";
            this.btn_abrir.Padding = new System.Windows.Forms.Padding(6, 0, 6, 0);
            this.btn_abrir.Size = new System.Drawing.Size(131, 45);
            this.btn_abrir.TabIndex = 3;
            this.btn_abrir.Text = "Abrir";
            this.btn_abrir.UseVisualStyleBackColor = true;
            this.btn_abrir.Click += new System.EventHandler(this.btn_abrir_Click);
            // 
            // btn_importar
            // 
            this.btn_importar.FlatAppearance.BorderColor = System.Drawing.Color.White;
            this.btn_importar.Font = new System.Drawing.Font("Microsoft Sans Serif", 18F, System.Drawing.FontStyle.Regular, System.Drawing.GraphicsUnit.Point, ((byte)(0)));
            this.btn_importar.ImageAlign = System.Drawing.ContentAlignment.MiddleRight;
            this.btn_importar.Location = new System.Drawing.Point(55, 278);
            this.btn_importar.Name = "btn_importar";
            this.btn_importar.Padding = new System.Windows.Forms.Padding(6, 0, 6, 0);
            this.btn_importar.Size = new System.Drawing.Size(131, 45);
            this.btn_importar.TabIndex = 4;
            this.btn_importar.Text = "Importar";
            this.btn_importar.UseVisualStyleBackColor = true;
            this.btn_importar.Click += new System.EventHandler(this.btn_importar_Click);
            // 
            // lbl_by
            // 
            this.lbl_by.AutoSize = true;
            this.lbl_by.Font = new System.Drawing.Font("Rockwell", 9.75F, ((System.Drawing.FontStyle)((System.Drawing.FontStyle.Bold | System.Drawing.FontStyle.Italic))), System.Drawing.GraphicsUnit.Point, ((byte)(0)));
            this.lbl_by.ForeColor = System.Drawing.SystemColors.MenuHighlight;
            this.lbl_by.Location = new System.Drawing.Point(12, 423);
            this.lbl_by.Name = "lbl_by";
            this.lbl_by.Size = new System.Drawing.Size(51, 18);
            this.lbl_by.TabIndex = 25;
            this.lbl_by.Text = "By SKA";
            // 
            // pctBox_SKA
            // 
            this.pctBox_SKA.Location = new System.Drawing.Point(279, 80);
            this.pctBox_SKA.Name = "pctBox_SKA";
            this.pctBox_SKA.Size = new System.Drawing.Size(427, 175);
            this.pctBox_SKA.SizeMode = System.Windows.Forms.PictureBoxSizeMode.StretchImage;
            this.pctBox_SKA.TabIndex = 26;
            this.pctBox_SKA.TabStop = false;
            // 
            // lbl_Titulo
            // 
            this.lbl_Titulo.AutoSize = true;
            this.lbl_Titulo.Font = new System.Drawing.Font("Nirmala UI", 20.25F, System.Drawing.FontStyle.Bold, System.Drawing.GraphicsUnit.Point, ((byte)(0)));
            this.lbl_Titulo.Location = new System.Drawing.Point(357, 308);
            this.lbl_Titulo.Name = "lbl_Titulo";
            this.lbl_Titulo.Size = new System.Drawing.Size(263, 37);
            this.lbl_Titulo.TabIndex = 27;
            this.lbl_Titulo.Text = "AutomateExcel.Pro";
            // 
            // lbl_subtitulo
            // 
            this.lbl_subtitulo.AutoSize = true;
            this.lbl_subtitulo.Font = new System.Drawing.Font("Nirmala UI", 15.75F, System.Drawing.FontStyle.Regular, System.Drawing.GraphicsUnit.Point, ((byte)(0)));
            this.lbl_subtitulo.Location = new System.Drawing.Point(339, 354);
            this.lbl_subtitulo.Name = "lbl_subtitulo";
            this.lbl_subtitulo.Size = new System.Drawing.Size(296, 30);
            this.lbl_subtitulo.TabIndex = 28;
            this.lbl_subtitulo.Text = "Veloz·Produtivo·Rápido·Prático";
            // 
            // Frm_Start
            // 
            this.AutoScaleDimensions = new System.Drawing.SizeF(6F, 13F);
            this.AutoScaleMode = System.Windows.Forms.AutoScaleMode.Font;
            this.BackColor = System.Drawing.Color.GhostWhite;
            this.BackgroundImageLayout = System.Windows.Forms.ImageLayout.Center;
            this.ClientSize = new System.Drawing.Size(800, 450);
            this.ControlBox = false;
            this.Controls.Add(this.lbl_subtitulo);
            this.Controls.Add(this.lbl_Titulo);
            this.Controls.Add(this.pctBox_SKA);
            this.Controls.Add(this.lbl_by);
            this.Controls.Add(this.btn_importar);
            this.Controls.Add(this.btn_abrir);
            this.Controls.Add(this.btn_criar);
            this.Controls.Add(this.btn_voltar);
            this.FormBorderStyle = System.Windows.Forms.FormBorderStyle.FixedSingle;
            this.Icon = ((System.Drawing.Icon)(resources.GetObject("$this.Icon")));
            this.MaximizeBox = false;
            this.Name = "Frm_Start";
            this.StartPosition = System.Windows.Forms.FormStartPosition.CenterScreen;
            this.Load += new System.EventHandler(this.Frm_Start_Load);
            ((System.ComponentModel.ISupportInitialize)(this.pctBox_SKA)).EndInit();
            this.ResumeLayout(false);
            this.PerformLayout();

        }

        #endregion

        private System.Windows.Forms.Button btn_voltar;
        private System.Windows.Forms.Button btn_criar;
        private System.Windows.Forms.Button btn_abrir;
        private System.Windows.Forms.Button btn_importar;
        private System.Windows.Forms.Label lbl_by;
        private System.Windows.Forms.PictureBox pctBox_SKA;
        private System.Windows.Forms.Label lbl_Titulo;
        private System.Windows.Forms.Label lbl_subtitulo;
    }
}