using Automation_API.Domain;
using System;
using System.Collections.Generic;
using System.Data.SQLite;
using System.Globalization;
using System.Linq;

namespace Automation_API.Services
{
    public class SqliteMacroGeometryReader
    {
        public BoundingBoxInfo ReadBoundingBox(string databasePath, List<string> warnings)
        {
            List<PointD> points = new List<PointD>();
            using (SQLiteConnection connection = new SQLiteConnection("Data Source=" + databasePath + ";Read Only=True;"))
            {
                connection.Open();
                CollectLinePoints(connection, points, warnings);
                CollectSymbolPoints(connection, points, warnings);
            }

            if (points.Count == 0)
            {
                warnings.Add("SQLite bounding box could not be calculated: no valid coordinates were found.");
                return new BoundingBoxInfo { Source = "SQLITE", IsKnown = false };
            }

            return new BoundingBoxInfo
            {
                MinX = points.Min(p => p.X),
                MinY = points.Min(p => p.Y),
                MaxX = points.Max(p => p.X),
                MaxY = points.Max(p => p.Y),
                Source = "SQLITE",
                IsKnown = true
            };
        }

        public void ReadSourceGrid(string databasePath, out double? width, out double? height)
        {
            width = null;
            height = null;
            using (SQLiteConnection connection = new SQLiteConnection("Data Source=" + databasePath + ";Read Only=True;"))
            {
                connection.Open();
                if (!HasColumns(connection, "tew_file", "fil_tit_columnnumber", "fil_tit_columnsize", "fil_tit_linenumber", "fil_tit_linesize"))
                {
                    return;
                }

                using (SQLiteCommand command = new SQLiteCommand("select fil_tit_columnnumber, fil_tit_columnsize, fil_tit_linenumber, fil_tit_linesize from tew_file limit 1", connection))
                using (SQLiteDataReader reader = command.ExecuteReader())
                {
                    if (reader.Read())
                    {
                        width = Math.Abs(ToDouble(reader["fil_tit_columnnumber"]) * ToDouble(reader["fil_tit_columnsize"]));
                        height = Math.Abs(ToDouble(reader["fil_tit_linenumber"]) * ToDouble(reader["fil_tit_linesize"]));
                    }
                }
            }
        }

        private static void CollectLinePoints(SQLiteConnection connection, List<PointD> points, List<string> warnings)
        {
            if (!HasColumns(connection, "tew_line", "lin_ptstartx", "lin_ptstarty", "lin_ptendx", "lin_ptendy"))
            {
                warnings.Add("SQLite table/columns not found: tew_line line coordinates.");
                return;
            }

            using (SQLiteCommand command = new SQLiteCommand("select lin_ptstartx, lin_ptstarty, lin_ptendx, lin_ptendy from tew_line", connection))
            using (SQLiteDataReader reader = command.ExecuteReader())
            {
                while (reader.Read())
                {
                    AddPoint(points, reader["lin_ptstartx"], reader["lin_ptstarty"], false);
                    AddPoint(points, reader["lin_ptendx"], reader["lin_ptendy"], false);
                }
            }
        }

        private static void CollectSymbolPoints(SQLiteConnection connection, List<PointD> points, List<string> warnings)
        {
            if (!HasColumns(connection, "tew_symbol", "sym_posx", "sym_posy"))
            {
                warnings.Add("SQLite table/columns not found: tew_symbol position coordinates.");
                return;
            }

            List<string> columns = GetColumns(connection, "tew_symbol");
            string sql = "select sym_posx, sym_posy" +
                         (columns.Contains("sym_posendx") ? ", sym_posendx" : "") +
                         (columns.Contains("sym_posendy") ? ", sym_posendy" : "") +
                         " from tew_symbol";

            using (SQLiteCommand command = new SQLiteCommand(sql, connection))
            using (SQLiteDataReader reader = command.ExecuteReader())
            {
                while (reader.Read())
                {
                    AddPoint(points, reader["sym_posx"], reader["sym_posy"], false);
                    if (columns.Contains("sym_posendx") && columns.Contains("sym_posendy"))
                    {
                        AddPoint(points, reader["sym_posendx"], reader["sym_posendy"], true);
                    }
                }
            }
        }

        private static void AddPoint(List<PointD> points, object x, object y, bool ignoreZeroZero)
        {
            double? px = TryDouble(x);
            double? py = TryDouble(y);
            if (!px.HasValue || !py.HasValue)
            {
                return;
            }

            if (ignoreZeroZero && Math.Abs(px.Value) < 0.000001 && Math.Abs(py.Value) < 0.000001)
            {
                return;
            }

            points.Add(new PointD(px.Value, py.Value));
        }

        private static bool HasTable(SQLiteConnection connection, string table)
        {
            using (SQLiteCommand command = new SQLiteCommand("select name from sqlite_master where type='table' and name=@name", connection))
            {
                command.Parameters.AddWithValue("@name", table);
                return command.ExecuteScalar() != null;
            }
        }

        private static bool HasColumns(SQLiteConnection connection, string table, params string[] columns)
        {
            List<string> actual = GetColumns(connection, table);
            return columns.All(c => actual.Contains(c));
        }

        private static List<string> GetColumns(SQLiteConnection connection, string table)
        {
            if (!HasTable(connection, table))
            {
                return new List<string>();
            }

            List<string> columns = new List<string>();
            using (SQLiteCommand command = new SQLiteCommand("pragma table_info(" + table + ")", connection))
            using (SQLiteDataReader reader = command.ExecuteReader())
            {
                while (reader.Read())
                {
                    columns.Add(Convert.ToString(reader["name"], CultureInfo.InvariantCulture));
                }
            }

            return columns;
        }

        private static double ToDouble(object value)
        {
            double? parsed = TryDouble(value);
            return parsed.HasValue ? parsed.Value : 0;
        }

        private static double? TryDouble(object value)
        {
            if (value == null || value == DBNull.Value)
            {
                return null;
            }

            double parsed;
            string text = Convert.ToString(value, CultureInfo.InvariantCulture);
            if (!double.TryParse(text, NumberStyles.Any, CultureInfo.InvariantCulture, out parsed))
            {
                return null;
            }

            if (double.IsNaN(parsed) || double.IsInfinity(parsed))
            {
                return null;
            }

            return parsed;
        }

        private struct PointD
        {
            public readonly double X;
            public readonly double Y;

            public PointD(double x, double y)
            {
                X = x;
                Y = y;
            }
        }
    }
}
