using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Threading.Tasks;
using System.Windows.Forms;
using Automation_API.Services;
using EwAPI;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

namespace Automation_API.Comandos
{
    public class Frm_ExaWebHost : Form
    {
        private readonly string excelFilePath;
        private readonly IEwApplicationX application;
        private readonly WebView2 webView;
        private ExaBridge bridge;

        public Frm_ExaWebHost(string excelFilePath, IEwApplicationX application)
        {
            this.excelFilePath = excelFilePath;
            this.application = application;

            Text = "AutomateExcel.Pro - Configurador EXA";
            Width = 1280;
            Height = 820;
            StartPosition = FormStartPosition.CenterScreen;
            MinimumSize = new System.Drawing.Size(1100, 720);

            webView = new WebView2
            {
                Dock = DockStyle.Fill
            };

            Controls.Add(webView);
            Load += Frm_ExaWebHost_Load;
        }

        private async void Frm_ExaWebHost_Load(object sender, EventArgs e)
        {
            try
            {
                await InicializarWebViewAsync();
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    "Não foi possível carregar a nova interface do AutomateExcel.Pro.\n\n" +
                    "Versão do Frm_ExaWebHost: DEBUG-CAMINHOS-2025-05-21\n\n" +
                    "Detalhes:\n\n" + ex,
                    "AutomateExcel.Pro",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error);
            }
        }

        private async Task InicializarWebViewAsync()
        {
            bridge = new ExaBridge(excelFilePath, application);

            string userDataFolder = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "SKA",
                "AutomateExcel.Pro",
                "WebView2UserData"
            );

            Directory.CreateDirectory(userDataFolder);

            CoreWebView2Environment environment =
                await CoreWebView2Environment.CreateAsync(null, userDataFolder);

            await webView.EnsureCoreWebView2Async(environment);

            webView.CoreWebView2.Settings.AreDefaultContextMenusEnabled = true;
            webView.CoreWebView2.Settings.AreDevToolsEnabled = true;
            webView.CoreWebView2.Settings.IsScriptEnabled = true;

            webView.CoreWebView2.WebMessageReceived += CoreWebView2_WebMessageReceived;

            string indexPath = LocalizarIndexHtml();

            if (string.IsNullOrWhiteSpace(indexPath) || !File.Exists(indexPath))
            {
                throw new FileNotFoundException(
                    "Arquivo index.html não encontrado.\n\n" +
                    "Caminhos testados:\n\n" +
                    string.Join("\n", ObterCaminhosPossiveis()),
                    "index.html"
                );
            }

            webView.CoreWebView2.Navigate(new Uri(indexPath).AbsoluteUri);
        }

        private async void CoreWebView2_WebMessageReceived(object sender, CoreWebView2WebMessageReceivedEventArgs e)
        {
            try
            {
                string requestJson = e.TryGetWebMessageAsString();
                string responseJson = bridge.Handle(requestJson);
                await EnviarRespostaAsync(responseJson);
            }
            catch (Exception ex)
            {
                string errorJson =
                    "{\"success\":false,\"error\":" +
                    ExaBridge.ToJavaScriptString(ex.Message) +
                    "}";

                await EnviarRespostaAsync(errorJson);
            }
        }

        private Task EnviarRespostaAsync(string responseJson)
        {
            string script = "window.EXA && window.EXA.receive(" +
                            ExaBridge.ToJavaScriptString(responseJson) +
                            ");";

            return webView.ExecuteScriptAsync(script);
        }

        private string LocalizarIndexHtml()
        {
            foreach (string pastaUi in ObterCaminhosPossiveis())
            {
                string indexPath = Path.Combine(pastaUi, "index.html");

                if (File.Exists(indexPath))
                    return indexPath;
            }

            return null;
        }

        private List<string> ObterCaminhosPossiveis()
        {
            List<string> caminhos = new List<string>();

            string assemblyLocation = Assembly.GetExecutingAssembly().Location;
            string assemblyDirectory = Path.GetDirectoryName(assemblyLocation);

            string baseDirectory = AppDomain.CurrentDomain.BaseDirectory;
            string startupPath = Application.StartupPath;
            string currentDirectory = Environment.CurrentDirectory;

            AdicionarCaminho(caminhos, Path.Combine(assemblyDirectory ?? "", "ui"));
            AdicionarCaminho(caminhos, Path.Combine(baseDirectory ?? "", "ui"));
            AdicionarCaminho(caminhos, Path.Combine(startupPath ?? "", "ui"));
            AdicionarCaminho(caminhos, Path.Combine(currentDirectory ?? "", "ui"));

            AdicionarCaminho(
                caminhos,
                Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
                    "SKA",
                    "AutomateExcel.Pro",
                    "ui"
                )
            );

            AdicionarCaminho(
                caminhos,
                @"C:\AUTOMATIONS\Excel Automation\Automation_API\bin\Debug\ui"
            );

            AdicionarCaminho(
                caminhos,
                @"C:\AUTOMATIONS\Excel Automation\Automation_API\ui"
            );

            if (!string.IsNullOrWhiteSpace(assemblyDirectory))
            {
                DirectoryInfo dir = new DirectoryInfo(assemblyDirectory);

                for (int i = 0; i < 6 && dir != null; i++)
                {
                    AdicionarCaminho(caminhos, Path.Combine(dir.FullName, "ui"));
                    dir = dir.Parent;
                }
            }

            return caminhos;
        }

        private void AdicionarCaminho(List<string> caminhos, string caminho)
        {
            if (string.IsNullOrWhiteSpace(caminho))
                return;

            if (!caminhos.Contains(caminho))
                caminhos.Add(caminho);
        }
    }
}