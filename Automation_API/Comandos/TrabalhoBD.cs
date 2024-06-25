using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Data.SqlClient;
using System.Windows.Forms;

namespace Automation_API.Comandos
{
    class TrabalhoBD
    {
        string NomeServidor;
        string UsuarioBD;
        string SenhaBD;
        string connectionString;
        string query;

        public TrabalhoBD(string NomeServidor, string UsuarioBD, string SenhaBD)
        {
            this.NomeServidor = NomeServidor;
            this.UsuarioBD = UsuarioBD;
            this.SenhaBD = SenhaBD;
            connectionString = "Server=" + NomeServidor + ";Database=tew_catalog;User Id=" + UsuarioBD + ";Password=" + SenhaBD + ";";
            query = ComponentesBanco();
        }

        private SqlConnection ConectaBD()
        {
            
            
                try
                {
                    SqlConnection connection = new SqlConnection(connectionString);
                    connection.Open();
                    MessageBox.Show("Conexão aberta com sucesso.");
                    return connection;
                }
                catch (Exception ex)
                {
                    MessageBox.Show("Ërro: " + ex.Message);
                    return null;
                }
            
        }
        public void CDV()
        {
            ConectaBD();
        }
        private string ComponentesBanco()
        {
            string Query = "SELECT DISTINCT " +
                " dados.cre_reference as referencia," +
                " dados.cre_manufacturer as fabricante," +
                " Descricao.trc_0 as Descricao," +
                " Categoria.tra_0 as Categoria " +
                " FROM tew_catalog.tew.tew_catreference as Dados" +
                " LEFT JOIN tew_catalog.tew.tew_trctranslatedtext as Descricao on Dados.cre_uid = Descricao.trc_cre_uid" +
                " LEFT JOIN tew_classification.tew.tew_node as IDCat on Dados.cre_nod_clauid = IDCat.nod_clauid" +
                " LEFT JOIN tew_classification.tew.tew_translatedtext as Categoria on IDCat.nod_id = Categoria.tra_objectid" +
                " Where Descricao.trc_lan_strid in ('pt', null) and Categoria.tra_lan_strid in ('pt')";

            return Query;
        }

        public List<DataItem> GetData()
        {
            List<DataItem> dataList = new List<DataItem>();
            SqlConnection connection = ConectaBD();
            if (connection != null)
            {
                try
                {
                    using (SqlCommand command = new SqlCommand(query, connection))
                    {
                        using (SqlDataReader reader = command.ExecuteReader())
                        {
                            while (reader.Read())
                            {
                                DataItem item = new DataItem
                                {
                                    Referencia = reader["referencia"].ToString(),
                                    Fabricante = reader["fabricante"].ToString(),
                                    Descricao = reader["Descricao"].ToString(),
                                    Categoria = reader["Categoria"].ToString()
                                };
                                dataList.Add(item);
                            }
                        }
                    }
                }
                catch (Exception ex)
                {
                    MessageBox.Show("Erro ao executar a query: " + ex.Message);
                }
                finally
                {
                    connection.Close();
                }
            }
            return dataList;
        }
    }
    public class DataItem
    {
        public string Referencia { get; set; }
        public string Fabricante { get; set; }
        public string Descricao { get; set; }
        public string Categoria { get; set; }
    }
}
