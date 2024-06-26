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
                    //MessageBox.Show("Conexão aberta com sucesso.");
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
            string Query = @"WITH NodeHierarchy AS( 
                SELECT 
                n.nod_id AS NodeID,
                    CAST(n.nod_id AS VARCHAR(MAX)) AS NodePath,
                    CAST(t.tra_0 AS VARCHAR(MAX)) AS PathDescription
                FROM
                    [tew_classification].[tew].[tew_node] AS n
                LEFT JOIN
                    [tew_classification].[tew].[tew_translatedtext] AS t
                ON
                    n.nod_id = t.tra_objectid
                WHERE
                    t.tra_lan_strid = 'pt'

                UNION ALL

                SELECT
                    nn.nnd_childid AS NodeID,
                    CAST(p.NodePath + ' > ' + CAST(nn.nnd_childid AS VARCHAR(MAX)) AS VARCHAR(MAX)) AS NodePath,
                    CAST(p.PathDescription + ' > ' + t.tra_0 AS VARCHAR(MAX)) AS PathDescription
                FROM
                    [tew_classification].[tew].[tew_nodenode] AS nn
                INNER JOIN
                    NodeHierarchy AS p
                ON
                    nn.nnd_parentid = p.NodeID
                INNER JOIN
                    [tew_classification].[tew].[tew_translatedtext] AS t
                ON
                    nn.nnd_childid = t.tra_objectid
                WHERE
                    t.tra_lan_strid = 'pt'
            )
            , DistinctNodeHierarchy AS(
                SELECT
                    NodeID,
                    NodePath,
                    PathDescription,
                    ROW_NUMBER() OVER (PARTITION BY NodeID ORDER BY LEN(NodePath) DESC) AS rn
                FROM
                    NodeHierarchy
            ), DescricaoComFallback AS(
                SELECT
                    dados.cre_uid,
                    COALESCE(Descricao.trc_0, '') AS trc_0
                FROM
                    [tew_catalog].[tew].[tew_catreference] AS dados
                LEFT JOIN
                    [tew_catalog].[tew].[tew_trctranslatedtext] AS Descricao
                ON
                    dados.cre_uid = Descricao.trc_cre_uid
                AND
                    Descricao.trc_lan_strid = 'pt'
            )
            SELECT
                DISTINCT
                dados.cre_reference AS referencia,
                dados.cre_manufacturer AS fabricante,
                DescricaoComFallback.trc_0 AS Descricao,
                Categoria.tra_0 AS Categoria,
                dnh.NodePath as caminho,
                dnh.PathDescription as pastas_caminho
            FROM
                [tew_catalog].[tew].[tew_catreference] AS dados
            LEFT JOIN
                 DescricaoComFallback
            ON
                dados.cre_uid = DescricaoComFallback.cre_uid
            LEFT JOIN
                [tew_classification].[tew].[tew_node] AS IDCat
            ON
                dados.cre_nod_clauid = IDCat.nod_clauid
            LEFT JOIN
                [tew_classification].[tew].[tew_translatedtext] AS Categoria
            ON
                IDCat.nod_id = Categoria.tra_objectid
            LEFT JOIN
                DistinctNodeHierarchy AS dnh
            ON
                IDCat.nod_id = dnh.NodeID
            WHERE
               Categoria.tra_lan_strid = 'pt'
                AND dnh.rn = 1

                And IDCat.nod_cla_id = 1
                order by dnh.PathDescription ASC";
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
                                    Categoria = reader["Categoria"].ToString(),
                                    Caminho = reader["caminho"].ToString(),
                                    Pastas_caminho = reader["pastas_caminho"].ToString()
                                    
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
        public string Caminho { get; set; }
        public string Pastas_caminho { get; set; }
    }
}
