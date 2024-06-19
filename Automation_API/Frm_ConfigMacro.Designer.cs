namespace Automation_API.Comandos
{
    partial class Frm_ConfigMacro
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
            this.lstBox_infos = new System.Windows.Forms.ListBox();
            this.lbl_Infos = new System.Windows.Forms.Label();
            this.lbl_Titulo1 = new System.Windows.Forms.Label();
            this.lbl_TipoFolha = new System.Windows.Forms.Label();
            this.txtBox_TipoFolha = new System.Windows.Forms.TextBox();
            this.lbl_DescricaoFolha = new System.Windows.Forms.Label();
            this.txtBox_MarkFolha = new System.Windows.Forms.TextBox();
            this.lbl_MarkFolha = new System.Windows.Forms.Label();
            this.ckBox_PosicaoPadrao = new System.Windows.Forms.CheckBox();
            this.txtBox_PosicaoY = new System.Windows.Forms.TextBox();
            this.lbl_PosicaoY = new System.Windows.Forms.Label();
            this.txtBox_posicaoX = new System.Windows.Forms.TextBox();
            this.lbl_PosicaoX = new System.Windows.Forms.Label();
            this.pnl_Separa = new System.Windows.Forms.Panel();
            this.lbl_Opcinal = new System.Windows.Forms.Label();
            this.lbl_Book = new System.Windows.Forms.Label();
            this.txtBox_Markbook = new System.Windows.Forms.TextBox();
            this.lbl_DsBook = new System.Windows.Forms.Label();
            this.txtBox_DsFolha = new System.Windows.Forms.TextBox();
            this.txtBox_DsBook = new System.Windows.Forms.TextBox();
            this.ckBox_FolhaExistente = new System.Windows.Forms.CheckBox();
            this.cmBox_ListaFolha = new System.Windows.Forms.ComboBox();
            this.cmBox_ListaBook = new System.Windows.Forms.ComboBox();
            this.ckBox_Book = new System.Windows.Forms.CheckBox();
            this.panel1 = new System.Windows.Forms.Panel();
            this.cmBox_Folder = new System.Windows.Forms.ComboBox();
            this.ckBox_FolderExiste = new System.Windows.Forms.CheckBox();
            this.txtBox_DsFolder = new System.Windows.Forms.TextBox();
            this.lbl_DescricaoFolder = new System.Windows.Forms.Label();
            this.lbl_Folder = new System.Windows.Forms.Label();
            this.txtBox_MarkFolder = new System.Windows.Forms.TextBox();
            this.btn_SalvarMacro = new System.Windows.Forms.Button();
            this.lbl_TituloVariavel = new System.Windows.Forms.Label();
            this.btn_VoltaSSalvar = new System.Windows.Forms.Button();
            this.flp_variais = new System.Windows.Forms.FlowLayoutPanel();
            this.btn_LimpaInfo = new System.Windows.Forms.Button();
            this.SuspendLayout();
            // 
            // lstBox_infos
            // 
            this.lstBox_infos.BackColor = System.Drawing.SystemColors.ScrollBar;
            this.lstBox_infos.Font = new System.Drawing.Font("Microsoft YaHei UI", 9.75F, System.Drawing.FontStyle.Regular, System.Drawing.GraphicsUnit.Point, ((byte)(0)));
            this.lstBox_infos.FormattingEnabled = true;
            this.lstBox_infos.ItemHeight = 19;
            this.lstBox_infos.Location = new System.Drawing.Point(1060, 41);
            this.lstBox_infos.MultiColumn = true;
            this.lstBox_infos.Name = "lstBox_infos";
            this.lstBox_infos.Size = new System.Drawing.Size(281, 232);
            this.lstBox_infos.TabIndex = 11;
            // 
            // lbl_Infos
            // 
            this.lbl_Infos.AutoSize = true;
            this.lbl_Infos.Font = new System.Drawing.Font("Nirmala UI", 12F, System.Drawing.FontStyle.Regular, System.Drawing.GraphicsUnit.Point, ((byte)(0)));
            this.lbl_Infos.Location = new System.Drawing.Point(1056, 9);
            this.lbl_Infos.Name = "lbl_Infos";
            this.lbl_Infos.Size = new System.Drawing.Size(89, 21);
            this.lbl_Infos.TabIndex = 12;
            this.lbl_Infos.Text = "Informação";
            // 
            // lbl_Titulo1
            // 
            this.lbl_Titulo1.AutoSize = true;
            this.lbl_Titulo1.Font = new System.Drawing.Font("Microsoft Sans Serif", 12F, System.Drawing.FontStyle.Bold, System.Drawing.GraphicsUnit.Point, ((byte)(0)));
            this.lbl_Titulo1.ForeColor = System.Drawing.Color.Red;
            this.lbl_Titulo1.Location = new System.Drawing.Point(12, 10);
            this.lbl_Titulo1.Name = "lbl_Titulo1";
            this.lbl_Titulo1.Size = new System.Drawing.Size(163, 20);
            this.lbl_Titulo1.TabIndex = 1;
            this.lbl_Titulo1.Text = "Ajuste Obrigatórios";
            // 
            // lbl_TipoFolha
            // 
            this.lbl_TipoFolha.AutoSize = true;
            this.lbl_TipoFolha.Font = new System.Drawing.Font("Microsoft Sans Serif", 9.75F, System.Drawing.FontStyle.Bold, System.Drawing.GraphicsUnit.Point, ((byte)(0)));
            this.lbl_TipoFolha.Location = new System.Drawing.Point(12, 182);
            this.lbl_TipoFolha.Name = "lbl_TipoFolha";
            this.lbl_TipoFolha.Size = new System.Drawing.Size(108, 16);
            this.lbl_TipoFolha.TabIndex = 9;
            this.lbl_TipoFolha.Text = "Tipo da Folha:";
            // 
            // txtBox_TipoFolha
            // 
            this.txtBox_TipoFolha.Font = new System.Drawing.Font("Microsoft Sans Serif", 9.75F, System.Drawing.FontStyle.Regular, System.Drawing.GraphicsUnit.Point, ((byte)(0)));
            this.txtBox_TipoFolha.Location = new System.Drawing.Point(141, 179);
            this.txtBox_TipoFolha.MaxLength = 999;
            this.txtBox_TipoFolha.Name = "txtBox_TipoFolha";
            this.txtBox_TipoFolha.Size = new System.Drawing.Size(66, 22);
            this.txtBox_TipoFolha.TabIndex = 10;
            this.txtBox_TipoFolha.Enter += new System.EventHandler(this.txtBox_TipoFolha_Enter);
            this.txtBox_TipoFolha.KeyPress += new System.Windows.Forms.KeyPressEventHandler(this.txtBox_TipoFolha_KeyPress);
            // 
            // lbl_DescricaoFolha
            // 
            this.lbl_DescricaoFolha.AutoSize = true;
            this.lbl_DescricaoFolha.Font = new System.Drawing.Font("Microsoft Sans Serif", 9.75F, System.Drawing.FontStyle.Bold, System.Drawing.GraphicsUnit.Point, ((byte)(0)));
            this.lbl_DescricaoFolha.Location = new System.Drawing.Point(12, 219);
            this.lbl_DescricaoFolha.Name = "lbl_DescricaoFolha";
            this.lbl_DescricaoFolha.Size = new System.Drawing.Size(147, 16);
            this.lbl_DescricaoFolha.TabIndex = 13;
            this.lbl_DescricaoFolha.Text = "Descrição da Folha:";
            // 
            // txtBox_MarkFolha
            // 
            this.txtBox_MarkFolha.Font = new System.Drawing.Font("Microsoft Sans Serif", 9.75F, System.Drawing.FontStyle.Regular, System.Drawing.GraphicsUnit.Point, ((byte)(0)));
            this.txtBox_MarkFolha.Location = new System.Drawing.Point(141, 145);
            this.txtBox_MarkFolha.MaxLength = 999;
            this.txtBox_MarkFolha.Name = "txtBox_MarkFolha";
            this.txtBox_MarkFolha.Size = new System.Drawing.Size(66, 22);
            this.txtBox_MarkFolha.TabIndex = 8;
            this.txtBox_MarkFolha.Enter += new System.EventHandler(this.txtBox_MarkFolha_Enter);
            this.txtBox_MarkFolha.KeyPress += new System.Windows.Forms.KeyPressEventHandler(this.txtBox_MarkFolha_KeyPress);
            // 
            // lbl_MarkFolha
            // 
            this.lbl_MarkFolha.AutoSize = true;
            this.lbl_MarkFolha.Font = new System.Drawing.Font("Microsoft Sans Serif", 9.75F, System.Drawing.FontStyle.Bold, System.Drawing.GraphicsUnit.Point, ((byte)(0)));
            this.lbl_MarkFolha.Location = new System.Drawing.Point(12, 151);
            this.lbl_MarkFolha.Name = "lbl_MarkFolha";
            this.lbl_MarkFolha.Size = new System.Drawing.Size(123, 16);
            this.lbl_MarkFolha.TabIndex = 7;
            this.lbl_MarkFolha.Text = "Marca da Folha: ";
            // 
            // ckBox_PosicaoPadrao
            // 
            this.ckBox_PosicaoPadrao.AutoSize = true;
            this.ckBox_PosicaoPadrao.Font = new System.Drawing.Font("Microsoft Sans Serif", 9.75F, System.Drawing.FontStyle.Bold, System.Drawing.GraphicsUnit.Point, ((byte)(0)));
            this.ckBox_PosicaoPadrao.Location = new System.Drawing.Point(16, 115);
            this.ckBox_PosicaoPadrao.Name = "ckBox_PosicaoPadrao";
            this.ckBox_PosicaoPadrao.Size = new System.Drawing.Size(237, 20);
            this.ckBox_PosicaoPadrao.TabIndex = 6;
            this.ckBox_PosicaoPadrao.Text = "Utilizar a Posição Padrão (0,0)";
            this.ckBox_PosicaoPadrao.UseVisualStyleBackColor = true;
            this.ckBox_PosicaoPadrao.CheckedChanged += new System.EventHandler(this.ckBox_PosicaoPadrao_CheckedChanged);
            // 
            // txtBox_PosicaoY
            // 
            this.txtBox_PosicaoY.Font = new System.Drawing.Font("Microsoft Sans Serif", 9.75F, System.Drawing.FontStyle.Regular, System.Drawing.GraphicsUnit.Point, ((byte)(0)));
            this.txtBox_PosicaoY.Location = new System.Drawing.Point(128, 76);
            this.txtBox_PosicaoY.MaxLength = 999;
            this.txtBox_PosicaoY.Name = "txtBox_PosicaoY";
            this.txtBox_PosicaoY.Size = new System.Drawing.Size(69, 22);
            this.txtBox_PosicaoY.TabIndex = 5;
            this.txtBox_PosicaoY.Enter += new System.EventHandler(this.txtBox_PosicaoY_Enter);
            this.txtBox_PosicaoY.KeyPress += new System.Windows.Forms.KeyPressEventHandler(this.txtBox_PosicaoY_KeyPress);
            // 
            // lbl_PosicaoY
            // 
            this.lbl_PosicaoY.AutoSize = true;
            this.lbl_PosicaoY.Font = new System.Drawing.Font("Microsoft Sans Serif", 9.75F, System.Drawing.FontStyle.Bold, System.Drawing.GraphicsUnit.Point, ((byte)(0)));
            this.lbl_PosicaoY.Location = new System.Drawing.Point(15, 79);
            this.lbl_PosicaoY.Name = "lbl_PosicaoY";
            this.lbl_PosicaoY.Size = new System.Drawing.Size(108, 16);
            this.lbl_PosicaoY.TabIndex = 4;
            this.lbl_PosicaoY.Text = "Posição do Y: ";
            // 
            // txtBox_posicaoX
            // 
            this.txtBox_posicaoX.BackColor = System.Drawing.SystemColors.Window;
            this.txtBox_posicaoX.Font = new System.Drawing.Font("Microsoft Sans Serif", 9.75F, System.Drawing.FontStyle.Regular, System.Drawing.GraphicsUnit.Point, ((byte)(0)));
            this.txtBox_posicaoX.Location = new System.Drawing.Point(128, 41);
            this.txtBox_posicaoX.MaxLength = 999;
            this.txtBox_posicaoX.Name = "txtBox_posicaoX";
            this.txtBox_posicaoX.Size = new System.Drawing.Size(69, 22);
            this.txtBox_posicaoX.TabIndex = 3;
            this.txtBox_posicaoX.Enter += new System.EventHandler(this.txtBox_posicaoX_Enter);
            this.txtBox_posicaoX.KeyPress += new System.Windows.Forms.KeyPressEventHandler(this.txtBox_posicaoX_KeyPress);
            // 
            // lbl_PosicaoX
            // 
            this.lbl_PosicaoX.AutoSize = true;
            this.lbl_PosicaoX.Font = new System.Drawing.Font("Microsoft Sans Serif", 9.75F, System.Drawing.FontStyle.Bold, System.Drawing.GraphicsUnit.Point, ((byte)(0)));
            this.lbl_PosicaoX.Location = new System.Drawing.Point(15, 44);
            this.lbl_PosicaoX.Name = "lbl_PosicaoX";
            this.lbl_PosicaoX.Size = new System.Drawing.Size(107, 16);
            this.lbl_PosicaoX.TabIndex = 2;
            this.lbl_PosicaoX.Text = "Posição do X: ";
            // 
            // pnl_Separa
            // 
            this.pnl_Separa.BorderStyle = System.Windows.Forms.BorderStyle.FixedSingle;
            this.pnl_Separa.Location = new System.Drawing.Point(307, 10);
            this.pnl_Separa.Name = "pnl_Separa";
            this.pnl_Separa.Size = new System.Drawing.Size(5, 347);
            this.pnl_Separa.TabIndex = 15;
            // 
            // lbl_Opcinal
            // 
            this.lbl_Opcinal.AutoSize = true;
            this.lbl_Opcinal.Font = new System.Drawing.Font("Microsoft Sans Serif", 12F, System.Drawing.FontStyle.Bold, System.Drawing.GraphicsUnit.Point, ((byte)(0)));
            this.lbl_Opcinal.ForeColor = System.Drawing.Color.DarkCyan;
            this.lbl_Opcinal.Location = new System.Drawing.Point(331, 10);
            this.lbl_Opcinal.Name = "lbl_Opcinal";
            this.lbl_Opcinal.Size = new System.Drawing.Size(144, 20);
            this.lbl_Opcinal.TabIndex = 16;
            this.lbl_Opcinal.Text = "Ajuste Opcionais";
            // 
            // lbl_Book
            // 
            this.lbl_Book.AutoSize = true;
            this.lbl_Book.Font = new System.Drawing.Font("Microsoft Sans Serif", 9.75F, System.Drawing.FontStyle.Bold, System.Drawing.GraphicsUnit.Point, ((byte)(0)));
            this.lbl_Book.Location = new System.Drawing.Point(332, 44);
            this.lbl_Book.Name = "lbl_Book";
            this.lbl_Book.Size = new System.Drawing.Size(114, 16);
            this.lbl_Book.TabIndex = 17;
            this.lbl_Book.Text = "Marca do Livro:";
            // 
            // txtBox_Markbook
            // 
            this.txtBox_Markbook.Font = new System.Drawing.Font("Microsoft Sans Serif", 9.75F, System.Drawing.FontStyle.Regular, System.Drawing.GraphicsUnit.Point, ((byte)(0)));
            this.txtBox_Markbook.Location = new System.Drawing.Point(461, 41);
            this.txtBox_Markbook.MaxLength = 256;
            this.txtBox_Markbook.Name = "txtBox_Markbook";
            this.txtBox_Markbook.Size = new System.Drawing.Size(69, 22);
            this.txtBox_Markbook.TabIndex = 18;
            this.txtBox_Markbook.Enter += new System.EventHandler(this.txtBox_Markbook_Enter);
            this.txtBox_Markbook.KeyPress += new System.Windows.Forms.KeyPressEventHandler(this.txtBox_Markbook_KeyPress);
            // 
            // lbl_DsBook
            // 
            this.lbl_DsBook.AutoSize = true;
            this.lbl_DsBook.Font = new System.Drawing.Font("Microsoft Sans Serif", 9.75F, System.Drawing.FontStyle.Bold, System.Drawing.GraphicsUnit.Point, ((byte)(0)));
            this.lbl_DsBook.Location = new System.Drawing.Point(332, 76);
            this.lbl_DsBook.Name = "lbl_DsBook";
            this.lbl_DsBook.Size = new System.Drawing.Size(142, 16);
            this.lbl_DsBook.TabIndex = 19;
            this.lbl_DsBook.Text = "Descrição do Livro:";
            // 
            // txtBox_DsFolha
            // 
            this.txtBox_DsFolha.AccessibleRole = System.Windows.Forms.AccessibleRole.ScrollBar;
            this.txtBox_DsFolha.Font = new System.Drawing.Font("Microsoft Sans Serif", 9.75F, System.Drawing.FontStyle.Regular, System.Drawing.GraphicsUnit.Point, ((byte)(0)));
            this.txtBox_DsFolha.Location = new System.Drawing.Point(15, 248);
            this.txtBox_DsFolha.MaxLength = 999999;
            this.txtBox_DsFolha.Multiline = true;
            this.txtBox_DsFolha.Name = "txtBox_DsFolha";
            this.txtBox_DsFolha.Size = new System.Drawing.Size(243, 74);
            this.txtBox_DsFolha.TabIndex = 20;
            this.txtBox_DsFolha.Enter += new System.EventHandler(this.txtBox_DsFolha_Enter);
            // 
            // txtBox_DsBook
            // 
            this.txtBox_DsBook.Font = new System.Drawing.Font("Microsoft Sans Serif", 9.75F, System.Drawing.FontStyle.Regular, System.Drawing.GraphicsUnit.Point, ((byte)(0)));
            this.txtBox_DsBook.Location = new System.Drawing.Point(335, 103);
            this.txtBox_DsBook.MaxLength = 999999;
            this.txtBox_DsBook.Multiline = true;
            this.txtBox_DsBook.Name = "txtBox_DsBook";
            this.txtBox_DsBook.Size = new System.Drawing.Size(263, 64);
            this.txtBox_DsBook.TabIndex = 21;
            this.txtBox_DsBook.Enter += new System.EventHandler(this.txtBox_DsBook_Enter);
            // 
            // ckBox_FolhaExistente
            // 
            this.ckBox_FolhaExistente.AutoSize = true;
            this.ckBox_FolhaExistente.Font = new System.Drawing.Font("Microsoft Sans Serif", 9.75F, System.Drawing.FontStyle.Bold, System.Drawing.GraphicsUnit.Point, ((byte)(0)));
            this.ckBox_FolhaExistente.Location = new System.Drawing.Point(15, 337);
            this.ckBox_FolhaExistente.Name = "ckBox_FolhaExistente";
            this.ckBox_FolhaExistente.Size = new System.Drawing.Size(184, 20);
            this.ckBox_FolhaExistente.TabIndex = 22;
            this.ckBox_FolhaExistente.Text = "Utilizar Folha Existente";
            this.ckBox_FolhaExistente.UseVisualStyleBackColor = true;
            this.ckBox_FolhaExistente.CheckedChanged += new System.EventHandler(this.ckBox_FolhaExistente_CheckedChanged);
            // 
            // cmBox_ListaFolha
            // 
            this.cmBox_ListaFolha.DropDownStyle = System.Windows.Forms.ComboBoxStyle.DropDownList;
            this.cmBox_ListaFolha.DropDownWidth = 126;
            this.cmBox_ListaFolha.FlatStyle = System.Windows.Forms.FlatStyle.Flat;
            this.cmBox_ListaFolha.Font = new System.Drawing.Font("Microsoft Sans Serif", 9.75F, System.Drawing.FontStyle.Regular, System.Drawing.GraphicsUnit.Point, ((byte)(0)));
            this.cmBox_ListaFolha.FormattingEnabled = true;
            this.cmBox_ListaFolha.Location = new System.Drawing.Point(205, 333);
            this.cmBox_ListaFolha.Name = "cmBox_ListaFolha";
            this.cmBox_ListaFolha.Size = new System.Drawing.Size(73, 24);
            this.cmBox_ListaFolha.TabIndex = 23;
            // 
            // cmBox_ListaBook
            // 
            this.cmBox_ListaBook.DropDownStyle = System.Windows.Forms.ComboBoxStyle.DropDownList;
            this.cmBox_ListaBook.DropDownWidth = 126;
            this.cmBox_ListaBook.FlatStyle = System.Windows.Forms.FlatStyle.Flat;
            this.cmBox_ListaBook.Font = new System.Drawing.Font("Microsoft Sans Serif", 9.75F, System.Drawing.FontStyle.Regular, System.Drawing.GraphicsUnit.Point, ((byte)(0)));
            this.cmBox_ListaBook.FormattingEnabled = true;
            this.cmBox_ListaBook.Location = new System.Drawing.Point(520, 178);
            this.cmBox_ListaBook.Name = "cmBox_ListaBook";
            this.cmBox_ListaBook.Size = new System.Drawing.Size(73, 24);
            this.cmBox_ListaBook.TabIndex = 25;
            // 
            // ckBox_Book
            // 
            this.ckBox_Book.AutoSize = true;
            this.ckBox_Book.Font = new System.Drawing.Font("Microsoft Sans Serif", 9.75F, System.Drawing.FontStyle.Bold, System.Drawing.GraphicsUnit.Point, ((byte)(0)));
            this.ckBox_Book.Location = new System.Drawing.Point(335, 182);
            this.ckBox_Book.Name = "ckBox_Book";
            this.ckBox_Book.Size = new System.Drawing.Size(179, 20);
            this.ckBox_Book.TabIndex = 24;
            this.ckBox_Book.Text = "Utilizar Livro Existente";
            this.ckBox_Book.UseVisualStyleBackColor = true;
            this.ckBox_Book.CheckedChanged += new System.EventHandler(this.ckBox_Book_CheckedChanged);
            // 
            // panel1
            // 
            this.panel1.BorderStyle = System.Windows.Forms.BorderStyle.FixedSingle;
            this.panel1.Location = new System.Drawing.Point(629, 10);
            this.panel1.Name = "panel1";
            this.panel1.Size = new System.Drawing.Size(5, 347);
            this.panel1.TabIndex = 16;
            // 
            // cmBox_Folder
            // 
            this.cmBox_Folder.DropDownStyle = System.Windows.Forms.ComboBoxStyle.DropDownList;
            this.cmBox_Folder.DropDownWidth = 126;
            this.cmBox_Folder.FlatStyle = System.Windows.Forms.FlatStyle.Flat;
            this.cmBox_Folder.Font = new System.Drawing.Font("Microsoft Sans Serif", 9.75F, System.Drawing.FontStyle.Regular, System.Drawing.GraphicsUnit.Point, ((byte)(0)));
            this.cmBox_Folder.FormattingEnabled = true;
            this.cmBox_Folder.Location = new System.Drawing.Point(526, 368);
            this.cmBox_Folder.Name = "cmBox_Folder";
            this.cmBox_Folder.Size = new System.Drawing.Size(73, 24);
            this.cmBox_Folder.TabIndex = 31;
            // 
            // ckBox_FolderExiste
            // 
            this.ckBox_FolderExiste.AutoSize = true;
            this.ckBox_FolderExiste.Font = new System.Drawing.Font("Microsoft Sans Serif", 9.75F, System.Drawing.FontStyle.Bold, System.Drawing.GraphicsUnit.Point, ((byte)(0)));
            this.ckBox_FolderExiste.Location = new System.Drawing.Point(335, 372);
            this.ckBox_FolderExiste.Name = "ckBox_FolderExiste";
            this.ckBox_FolderExiste.Size = new System.Drawing.Size(185, 20);
            this.ckBox_FolderExiste.TabIndex = 30;
            this.ckBox_FolderExiste.Text = "Utilizar Pasta Existente";
            this.ckBox_FolderExiste.UseVisualStyleBackColor = true;
            this.ckBox_FolderExiste.CheckedChanged += new System.EventHandler(this.ckBox_FolderExiste_CheckedChanged);
            // 
            // txtBox_DsFolder
            // 
            this.txtBox_DsFolder.Font = new System.Drawing.Font("Microsoft Sans Serif", 9.75F, System.Drawing.FontStyle.Regular, System.Drawing.GraphicsUnit.Point, ((byte)(0)));
            this.txtBox_DsFolder.Location = new System.Drawing.Point(335, 293);
            this.txtBox_DsFolder.MaxLength = 999999;
            this.txtBox_DsFolder.Multiline = true;
            this.txtBox_DsFolder.Name = "txtBox_DsFolder";
            this.txtBox_DsFolder.Size = new System.Drawing.Size(263, 64);
            this.txtBox_DsFolder.TabIndex = 29;
            this.txtBox_DsFolder.Enter += new System.EventHandler(this.txtBox_DsFolder_Enter);
            // 
            // lbl_DescricaoFolder
            // 
            this.lbl_DescricaoFolder.AutoSize = true;
            this.lbl_DescricaoFolder.Font = new System.Drawing.Font("Microsoft Sans Serif", 9.75F, System.Drawing.FontStyle.Bold, System.Drawing.GraphicsUnit.Point, ((byte)(0)));
            this.lbl_DescricaoFolder.Location = new System.Drawing.Point(332, 266);
            this.lbl_DescricaoFolder.Name = "lbl_DescricaoFolder";
            this.lbl_DescricaoFolder.Size = new System.Drawing.Size(144, 16);
            this.lbl_DescricaoFolder.TabIndex = 28;
            this.lbl_DescricaoFolder.Text = "Descrição da Pasta";
            // 
            // lbl_Folder
            // 
            this.lbl_Folder.AutoSize = true;
            this.lbl_Folder.Font = new System.Drawing.Font("Microsoft Sans Serif", 9.75F, System.Drawing.FontStyle.Bold, System.Drawing.GraphicsUnit.Point, ((byte)(0)));
            this.lbl_Folder.Location = new System.Drawing.Point(332, 234);
            this.lbl_Folder.Name = "lbl_Folder";
            this.lbl_Folder.Size = new System.Drawing.Size(124, 16);
            this.lbl_Folder.TabIndex = 26;
            this.lbl_Folder.Text = "Marca da Pasta: ";
            // 
            // txtBox_MarkFolder
            // 
            this.txtBox_MarkFolder.Font = new System.Drawing.Font("Microsoft Sans Serif", 9.75F, System.Drawing.FontStyle.Regular, System.Drawing.GraphicsUnit.Point, ((byte)(0)));
            this.txtBox_MarkFolder.Location = new System.Drawing.Point(461, 231);
            this.txtBox_MarkFolder.MaxLength = 256;
            this.txtBox_MarkFolder.Name = "txtBox_MarkFolder";
            this.txtBox_MarkFolder.Size = new System.Drawing.Size(69, 22);
            this.txtBox_MarkFolder.TabIndex = 27;
            this.txtBox_MarkFolder.Enter += new System.EventHandler(this.txtBox_MarkFolder_Enter);
            this.txtBox_MarkFolder.KeyPress += new System.Windows.Forms.KeyPressEventHandler(this.txtBox_Folder_KeyPress);
            // 
            // btn_SalvarMacro
            // 
            this.btn_SalvarMacro.Location = new System.Drawing.Point(12, 583);
            this.btn_SalvarMacro.Name = "btn_SalvarMacro";
            this.btn_SalvarMacro.Size = new System.Drawing.Size(147, 46);
            this.btn_SalvarMacro.TabIndex = 32;
            this.btn_SalvarMacro.Text = "Salvar Informações";
            this.btn_SalvarMacro.UseVisualStyleBackColor = true;
            this.btn_SalvarMacro.Click += new System.EventHandler(this.btn_SalvarMacro_Click);
            // 
            // lbl_TituloVariavel
            // 
            this.lbl_TituloVariavel.AutoSize = true;
            this.lbl_TituloVariavel.Font = new System.Drawing.Font("Microsoft Sans Serif", 12F, System.Drawing.FontStyle.Bold, System.Drawing.GraphicsUnit.Point, ((byte)(0)));
            this.lbl_TituloVariavel.ForeColor = System.Drawing.Color.Blue;
            this.lbl_TituloVariavel.Location = new System.Drawing.Point(650, 10);
            this.lbl_TituloVariavel.Name = "lbl_TituloVariavel";
            this.lbl_TituloVariavel.Size = new System.Drawing.Size(161, 20);
            this.lbl_TituloVariavel.TabIndex = 33;
            this.lbl_TituloVariavel.Text = "Variáveis da Macro";
            // 
            // btn_VoltaSSalvar
            // 
            this.btn_VoltaSSalvar.Location = new System.Drawing.Point(205, 583);
            this.btn_VoltaSSalvar.Name = "btn_VoltaSSalvar";
            this.btn_VoltaSSalvar.Size = new System.Drawing.Size(147, 46);
            this.btn_VoltaSSalvar.TabIndex = 34;
            this.btn_VoltaSSalvar.Text = "Voltar ao Projeto";
            this.btn_VoltaSSalvar.UseVisualStyleBackColor = true;
            this.btn_VoltaSSalvar.Click += new System.EventHandler(this.btn_VoltaSSalvar_Click);
            // 
            // flp_variais
            // 
            this.flp_variais.AutoScroll = true;
            this.flp_variais.Location = new System.Drawing.Point(649, 40);
            this.flp_variais.Name = "flp_variais";
            this.flp_variais.Size = new System.Drawing.Size(385, 566);
            this.flp_variais.TabIndex = 385;
            // 
            // btn_LimpaInfo
            // 
            this.btn_LimpaInfo.Location = new System.Drawing.Point(405, 583);
            this.btn_LimpaInfo.Name = "btn_LimpaInfo";
            this.btn_LimpaInfo.Size = new System.Drawing.Size(147, 46);
            this.btn_LimpaInfo.TabIndex = 386;
            this.btn_LimpaInfo.Text = "Limpa Imformações";
            this.btn_LimpaInfo.UseVisualStyleBackColor = true;
            this.btn_LimpaInfo.Click += new System.EventHandler(this.btn_LimpaInfo_Click);
            // 
            // Frm_ConfigMacro
            // 
            this.AutoScaleDimensions = new System.Drawing.SizeF(6F, 13F);
            this.AutoScaleMode = System.Windows.Forms.AutoScaleMode.Font;
            this.ClientSize = new System.Drawing.Size(1366, 641);
            this.Controls.Add(this.btn_LimpaInfo);
            this.Controls.Add(this.flp_variais);
            this.Controls.Add(this.btn_VoltaSSalvar);
            this.Controls.Add(this.lbl_TituloVariavel);
            this.Controls.Add(this.btn_SalvarMacro);
            this.Controls.Add(this.cmBox_Folder);
            this.Controls.Add(this.ckBox_FolderExiste);
            this.Controls.Add(this.txtBox_DsFolder);
            this.Controls.Add(this.lbl_DescricaoFolder);
            this.Controls.Add(this.lbl_Folder);
            this.Controls.Add(this.txtBox_MarkFolder);
            this.Controls.Add(this.panel1);
            this.Controls.Add(this.cmBox_ListaBook);
            this.Controls.Add(this.ckBox_Book);
            this.Controls.Add(this.cmBox_ListaFolha);
            this.Controls.Add(this.ckBox_FolhaExistente);
            this.Controls.Add(this.txtBox_DsBook);
            this.Controls.Add(this.txtBox_DsFolha);
            this.Controls.Add(this.lbl_DsBook);
            this.Controls.Add(this.lbl_Book);
            this.Controls.Add(this.txtBox_Markbook);
            this.Controls.Add(this.lbl_Opcinal);
            this.Controls.Add(this.pnl_Separa);
            this.Controls.Add(this.lbl_PosicaoX);
            this.Controls.Add(this.txtBox_posicaoX);
            this.Controls.Add(this.lbl_Infos);
            this.Controls.Add(this.lbl_PosicaoY);
            this.Controls.Add(this.lstBox_infos);
            this.Controls.Add(this.txtBox_PosicaoY);
            this.Controls.Add(this.ckBox_PosicaoPadrao);
            this.Controls.Add(this.lbl_MarkFolha);
            this.Controls.Add(this.lbl_Titulo1);
            this.Controls.Add(this.txtBox_MarkFolha);
            this.Controls.Add(this.lbl_TipoFolha);
            this.Controls.Add(this.lbl_DescricaoFolha);
            this.Controls.Add(this.txtBox_TipoFolha);
            this.FormBorderStyle = System.Windows.Forms.FormBorderStyle.FixedSingle;
            this.MaximizeBox = false;
            this.Name = "Frm_ConfigMacro";
            this.StartPosition = System.Windows.Forms.FormStartPosition.CenterParent;
            this.Text = "Ajuste da Macro";
            this.Load += new System.EventHandler(this.Frm_ConfigMacro_Load);
            this.ResumeLayout(false);
            this.PerformLayout();

        }

        #endregion
        private System.Windows.Forms.ListBox lstBox_infos;
        private System.Windows.Forms.Label lbl_Infos;
        private System.Windows.Forms.Label lbl_Titulo1;
        private System.Windows.Forms.Label lbl_TipoFolha;
        private System.Windows.Forms.TextBox txtBox_TipoFolha;
        private System.Windows.Forms.Label lbl_DescricaoFolha;
        private System.Windows.Forms.TextBox txtBox_MarkFolha;
        private System.Windows.Forms.Label lbl_MarkFolha;
        private System.Windows.Forms.CheckBox ckBox_PosicaoPadrao;
        private System.Windows.Forms.TextBox txtBox_PosicaoY;
        private System.Windows.Forms.Label lbl_PosicaoY;
        private System.Windows.Forms.TextBox txtBox_posicaoX;
        private System.Windows.Forms.Label lbl_PosicaoX;
        private System.Windows.Forms.Panel pnl_Separa;
        private System.Windows.Forms.Label lbl_Opcinal;
        private System.Windows.Forms.Label lbl_Book;
        private System.Windows.Forms.TextBox txtBox_Markbook;
        private System.Windows.Forms.Label lbl_DsBook;
        private System.Windows.Forms.TextBox txtBox_DsFolha;
        private System.Windows.Forms.TextBox txtBox_DsBook;
        private System.Windows.Forms.CheckBox ckBox_FolhaExistente;
        private System.Windows.Forms.ComboBox cmBox_ListaFolha;
        private System.Windows.Forms.ComboBox cmBox_ListaBook;
        private System.Windows.Forms.CheckBox ckBox_Book;
        private System.Windows.Forms.Panel panel1;
        private System.Windows.Forms.ComboBox cmBox_Folder;
        private System.Windows.Forms.CheckBox ckBox_FolderExiste;
        private System.Windows.Forms.TextBox txtBox_DsFolder;
        private System.Windows.Forms.Label lbl_DescricaoFolder;
        private System.Windows.Forms.Label lbl_Folder;
        private System.Windows.Forms.TextBox txtBox_MarkFolder;
        private System.Windows.Forms.Button btn_SalvarMacro;
        private System.Windows.Forms.Label lbl_TituloVariavel;
        private System.Windows.Forms.Button btn_VoltaSSalvar;
        private System.Windows.Forms.FlowLayoutPanel flp_variais;
        private System.Windows.Forms.Button btn_LimpaInfo;
    }
}