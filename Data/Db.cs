using System;
using System.Data;
using System.Data.SQLite;   // NuGet: System.Data.SQLite.Core
using System.IO;

namespace Optica.Data
{
    public static class Db
    {
        public static readonly string FilePath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "optica.db");
        public static string ConnStr => $"Data Source={FilePath};Version=3;";

        static Db()
        {
            EnsureSchema();
        }

        public static void EnsureSchema()
        {
            using var con = new SQLiteConnection(ConnStr);
            con.Open();
            using var cmd = con.CreateCommand();
            cmd.CommandText = @"
CREATE TABLE IF NOT EXISTS Cliente (
    Documento   TEXT PRIMARY KEY,
    Nombre      TEXT NOT NULL,
    Antecedentes TEXT,
    Edad        TEXT,
    Telefono    TEXT
);
CREATE TABLE IF NOT EXISTS Cita (
    Id           TEXT PRIMARY KEY,
    Fecha_Hora   TEXT NOT NULL,   -- 'YYYY-MM-DD HH:MM'
    Estado       TEXT,
    Observaciones TEXT
);
CREATE TABLE IF NOT EXISTS Documento_Cita (
    IdDocCita   TEXT PRIMARY KEY,
    DocumentoFK TEXT NOT NULL,
    IdCitaFK    TEXT NOT NULL,
    FOREIGN KEY (DocumentoFK) REFERENCES Cliente (Documento),
    FOREIGN KEY (IdCitaFK)    REFERENCES Cita (Id)
);";
            cmd.ExecuteNonQuery();
        }

        public static int Execute(string sql, params (string name, object value)[] p)
        {
            using var con = new SQLiteConnection(ConnStr);
            con.Open();
            using var cmd = con.CreateCommand();
            cmd.CommandText = sql;
            foreach (var t in p)
                cmd.Parameters.AddWithValue(t.name, t.value ?? DBNull.Value);
            return cmd.ExecuteNonQuery();
        }

        public static object Scalar(string sql, params (string name, object value)[] p)
        {
            using var con = new SQLiteConnection(ConnStr);
            con.Open();
            using var cmd = con.CreateCommand();
            cmd.CommandText = sql;
            foreach (var t in p)
                cmd.Parameters.AddWithValue(t.name, t.value ?? DBNull.Value);
            return cmd.ExecuteScalar();
        }

        public static DataTable Query(string sql, params (string name, object value)[] p)
        {
            using var con = new SQLiteConnection(ConnStr);
            con.Open();
            using var cmd = con.CreateCommand();
            cmd.CommandText = sql;
            foreach (var t in p)
                cmd.Parameters.AddWithValue(t.name, t.value ?? DBNull.Value);

            using var da = new SQLiteDataAdapter(cmd);
            var dt = new DataTable();
            da.Fill(dt);
            return dt;
        }
    }
}
