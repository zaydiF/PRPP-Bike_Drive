using System;
using System.Collections.Generic;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;

namespace BikeDrive
{
    internal sealed class SqliteFailure : Exception
    {
        public readonly int Code;

        public SqliteFailure(int code, string message) : base(message)
        {
            Code = code;
        }
    }

    internal sealed class Database : IDisposable
    {
        private const string Library = "winsqlite3.dll";
        private const CallingConvention Call = CallingConvention.Cdecl;
        private const int Row = 100;
        private const int Done = 101;
        private IntPtr handle;

        [DllImport(Library, CallingConvention = Call)]
        private static extern int sqlite3_open_v2(byte[] file, out IntPtr database, int flags, IntPtr vfs);
        [DllImport(Library, CallingConvention = Call)]
        private static extern int sqlite3_busy_timeout(IntPtr database, int milliseconds);
        [DllImport(Library, CallingConvention = Call)]
        private static extern int sqlite3_close(IntPtr database);
        [DllImport(Library, CallingConvention = Call)]
        private static extern IntPtr sqlite3_errmsg(IntPtr database);
        [DllImport(Library, CallingConvention = Call)]
        private static extern int sqlite3_exec(IntPtr database, byte[] sql, IntPtr callback, IntPtr state, IntPtr error);
        [DllImport(Library, CallingConvention = Call)]
        private static extern int sqlite3_prepare_v2(IntPtr database, byte[] sql, int length, out IntPtr statement, IntPtr tail);
        [DllImport(Library, CallingConvention = Call)]
        private static extern int sqlite3_step(IntPtr statement);
        [DllImport(Library, CallingConvention = Call)]
        private static extern int sqlite3_finalize(IntPtr statement);
        [DllImport(Library, CallingConvention = Call)]
        private static extern int sqlite3_changes(IntPtr database);
        [DllImport(Library, CallingConvention = Call)]
        private static extern int sqlite3_bind_parameter_count(IntPtr statement);
        [DllImport(Library, CallingConvention = Call)]
        private static extern int sqlite3_bind_null(IntPtr statement, int index);
        [DllImport(Library, CallingConvention = Call)]
        private static extern int sqlite3_bind_int64(IntPtr statement, int index, long value);
        [DllImport(Library, CallingConvention = Call)]
        private static extern int sqlite3_bind_text(IntPtr statement, int index, byte[] value, int length, IntPtr destructor);
        [DllImport(Library, CallingConvention = Call)]
        private static extern int sqlite3_column_count(IntPtr statement);
        [DllImport(Library, CallingConvention = Call)]
        private static extern IntPtr sqlite3_column_text(IntPtr statement, int index);
        [DllImport(Library, CallingConvention = Call)]
        private static extern int sqlite3_column_bytes(IntPtr statement, int index);

        public Database(string file)
        {
            try
            {
                Check(sqlite3_open_v2(Utf8(file), out handle, 6, IntPtr.Zero));
                Check(sqlite3_busy_timeout(handle, 3000));
                Script("PRAGMA foreign_keys = ON;");
            }
            catch
            {
                Dispose();
                throw;
            }
        }

        private static byte[] Utf8(string value)
        {
            return Encoding.UTF8.GetBytes(value + "\0");
        }

        private static string ReadText(IntPtr text, int length)
        {
            if (text == IntPtr.Zero)
                return null;
            if (length < 0)
            {
                length = 0;
                while (Marshal.ReadByte(text, length) != 0)
                    length++;
            }
            var bytes = new byte[length];
            Marshal.Copy(text, bytes, 0, length);
            return Encoding.UTF8.GetString(bytes);
        }

        private void Check(int code)
        {
            if (code != 0)
                throw new SqliteFailure(code, handle == IntPtr.Zero
                    ? "Cannot initialize SQLite." : ReadText(sqlite3_errmsg(handle), -1));
        }

        public void Script(string trustedSql)
        {
            Check(sqlite3_exec(handle, Utf8(trustedSql), IntPtr.Zero, IntPtr.Zero, IntPtr.Zero));
        }

        public T Transaction<T>(Func<T> action)
        {
            Script("BEGIN IMMEDIATE;");
            try
            {
                T result = action();
                Script("COMMIT;");
                return result;
            }
            catch
            {
                Script("ROLLBACK;");
                throw;
            }
        }

        private IntPtr Prepare(string sql, object[] values)
        {
            IntPtr statement;
            Check(sqlite3_prepare_v2(handle, Utf8(sql), -1, out statement, IntPtr.Zero));
            try
            {
                if (sqlite3_bind_parameter_count(statement) != values.Length)
                    throw new ArgumentException("SQLite parameter count mismatch.");
                for (int i = 0; i < values.Length; i++)
                {
                    object value = values[i];
                    if (value == null)
                        Check(sqlite3_bind_null(statement, i + 1));
                    else if (value is string)
                    {
                        byte[] bytes = Utf8((string)value);
                        // SQLITE_TRANSIENT asks SQLite to own a copy of the temporary byte array.
                        Check(sqlite3_bind_text(statement, i + 1, bytes, bytes.Length - 1, new IntPtr(-1)));
                    }
                    else
                        Check(sqlite3_bind_int64(statement, i + 1, Convert.ToInt64(value, CultureInfo.InvariantCulture)));
                }
                return statement;
            }
            catch
            {
                sqlite3_finalize(statement);
                throw;
            }
        }

        public int Execute(string sql, params object[] values)
        {
            IntPtr statement = Prepare(sql, values);
            try
            {
                int result = sqlite3_step(statement);
                if (result != Done)
                    Check(result);
                return sqlite3_changes(handle);
            }
            finally
            {
                sqlite3_finalize(statement);
            }
        }

        public List<string[]> Query(string sql, params object[] values)
        {
            IntPtr statement = Prepare(sql, values);
            try
            {
                var rows = new List<string[]>();
                int result;
                while ((result = sqlite3_step(statement)) == Row)
                {
                    var columns = new string[sqlite3_column_count(statement)];
                    for (int i = 0; i < columns.Length; i++)
                    {
                        IntPtr pointer = sqlite3_column_text(statement, i);
                        columns[i] = ReadText(pointer, sqlite3_column_bytes(statement, i));
                    }
                    rows.Add(columns);
                }
                if (result != Done)
                    Check(result);
                return rows;
            }
            finally
            {
                sqlite3_finalize(statement);
            }
        }

        public void Dispose()
        {
            if (handle != IntPtr.Zero)
            {
                sqlite3_close(handle);
                handle = IntPtr.Zero;
            }
        }
    }
}
