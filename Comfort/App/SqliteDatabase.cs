using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;

namespace Comfort
{
    internal sealed class SqliteException : Exception
    {
        public int ResultCode { get; private set; }

        public SqliteException(int resultCode, string message) : base(message)
        {
            ResultCode = resultCode;
        }
    }

    internal sealed class SqliteDatabase : IDisposable
    {
        private const int RowCode = 100;
        private const int DoneCode = 101;
        private IntPtr handle;

        public SqliteDatabase(string path)
        {
            const int readWrite = 2;
            const int create = 4;
            int result = Native.Open(Utf8(path), out handle, readWrite | create, IntPtr.Zero);
            try
            {
                Check(result);
                Check(Native.BusyTimeout(handle, 3000));
                Execute("PRAGMA foreign_keys = ON;");
            }
            catch
            {
                Dispose();
                throw;
            }
        }

        public long LastInsertedId { get { return Native.LastInsertRowId(handle); } }
        public int Changes { get { return Native.Changes(handle); } }

        public void Execute(string sql)
        {
            Check(Native.Exec(handle, Utf8(sql), IntPtr.Zero, IntPtr.Zero, IntPtr.Zero));
        }

        public List<T> Query<T>(string sql, Func<Row, T> read, params object[] parameters)
        {
            var results = new List<T>();
            IntPtr statement;
            Check(Native.Prepare(handle, Utf8(sql), -1, out statement, IntPtr.Zero));
            try
            {
                for (int index = 0; index < parameters.Length; index++)
                {
                    var text = parameters[index] as string;
                    if (text != null)
                    {
                        byte[] bytes = Utf8(text);
                        // SQLITE_TRANSIENT tells SQLite to own a copy beyond this P/Invoke.
                        Check(Native.BindText(statement, index + 1, bytes, bytes.Length - 1, new IntPtr(-1)));
                    }
                    else
                    {
                        Check(Native.BindInt64(statement, index + 1, Convert.ToInt64(parameters[index])));
                    }
                }

                int result;
                while ((result = Native.Step(statement)) == RowCode)
                    results.Add(read(new Row(statement)));
                if (result != DoneCode)
                    Check(result);
                return results;
            }
            finally
            {
                Native.Finalize(statement);
            }
        }

        private void Check(int result)
        {
            if (result != 0)
            {
                string message = handle == IntPtr.Zero ? "Could not allocate database handle."
                    : Marshal.PtrToStringUni(Native.ErrorMessage(handle));
                throw new SqliteException(result, message);
            }
        }

        private static byte[] Utf8(string text)
        {
            return Encoding.UTF8.GetBytes(text + '\0');
        }

        public void Dispose()
        {
            if (handle == IntPtr.Zero)
                return;
            Native.Close(handle);
            handle = IntPtr.Zero;
        }

        internal struct Row
        {
            private readonly IntPtr statement;

            internal Row(IntPtr statement)
            {
                this.statement = statement;
            }

            public long Integer(int column)
            {
                return Native.ColumnInt64(statement, column);
            }

            public decimal Number(int column)
            {
                return (decimal)Native.ColumnDouble(statement, column);
            }

            public string Text(int column)
            {
                IntPtr text = Native.ColumnText(statement, column);
                int size = Native.ColumnBytes(statement, column);
                if (size == 0)
                    return String.Empty;
                var bytes = new byte[size];
                Marshal.Copy(text, bytes, 0, size);
                return Encoding.UTF8.GetString(bytes);
            }
        }

        private static class Native
        {
            private const string Library = "winsqlite3.dll";
            private const CallingConvention Convention = CallingConvention.Cdecl;

            [DllImport(Library, EntryPoint = "sqlite3_open_v2", CallingConvention = Convention)]
            internal static extern int Open(byte[] path, out IntPtr db, int flags, IntPtr vfs);

            [DllImport(Library, EntryPoint = "sqlite3_close", CallingConvention = Convention)]
            internal static extern int Close(IntPtr db);

            [DllImport(Library, EntryPoint = "sqlite3_errmsg16", CallingConvention = Convention)]
            internal static extern IntPtr ErrorMessage(IntPtr db);

            [DllImport(Library, EntryPoint = "sqlite3_busy_timeout", CallingConvention = Convention)]
            internal static extern int BusyTimeout(IntPtr db, int milliseconds);

            [DllImport(Library, EntryPoint = "sqlite3_exec", CallingConvention = Convention)]
            internal static extern int Exec(IntPtr db, byte[] sql, IntPtr callback, IntPtr context, IntPtr error);

            [DllImport(Library, EntryPoint = "sqlite3_prepare_v2", CallingConvention = Convention)]
            internal static extern int Prepare(IntPtr db, byte[] sql, int length, out IntPtr statement, IntPtr tail);

            [DllImport(Library, EntryPoint = "sqlite3_step", CallingConvention = Convention)]
            internal static extern int Step(IntPtr statement);

            [DllImport(Library, EntryPoint = "sqlite3_finalize", CallingConvention = Convention)]
            internal static extern int Finalize(IntPtr statement);

            [DllImport(Library, EntryPoint = "sqlite3_bind_int64", CallingConvention = Convention)]
            internal static extern int BindInt64(IntPtr statement, int index, long value);

            [DllImport(Library, EntryPoint = "sqlite3_bind_text", CallingConvention = Convention)]
            internal static extern int BindText(IntPtr statement, int index, byte[] value, int length, IntPtr destructor);

            [DllImport(Library, EntryPoint = "sqlite3_column_int64", CallingConvention = Convention)]
            internal static extern long ColumnInt64(IntPtr statement, int column);

            [DllImport(Library, EntryPoint = "sqlite3_column_double", CallingConvention = Convention)]
            internal static extern double ColumnDouble(IntPtr statement, int column);

            [DllImport(Library, EntryPoint = "sqlite3_column_text", CallingConvention = Convention)]
            internal static extern IntPtr ColumnText(IntPtr statement, int column);

            [DllImport(Library, EntryPoint = "sqlite3_column_bytes", CallingConvention = Convention)]
            internal static extern int ColumnBytes(IntPtr statement, int column);

            [DllImport(Library, EntryPoint = "sqlite3_last_insert_rowid", CallingConvention = Convention)]
            internal static extern long LastInsertRowId(IntPtr db);

            [DllImport(Library, EntryPoint = "sqlite3_changes", CallingConvention = Convention)]
            internal static extern int Changes(IntPtr db);
        }
    }
}
