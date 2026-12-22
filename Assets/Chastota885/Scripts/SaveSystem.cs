using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using UnityEngine;

namespace Chastota885
{
    // Windows x64, Mono. Windows authentication; no passwords or SQL credentials in the client.
    internal static class LocalSql
    {
        internal const string Schema = @"
SET NOCOUNT ON;
SET XACT_ABORT ON;
IF OBJECT_ID(N'dbo.GameSaves', N'U') IS NULL
BEGIN
 BEGIN TRANSACTION;
 DECLARE @lock int;
 EXEC @lock=sys.sp_getapplock @Resource=N'Chastota885.schema1', @LockMode='Exclusive', @LockOwner='Transaction', @LockTimeout=5000;
 IF @lock < 0 THROW 51000, 'Schema is busy', 1;
 IF OBJECT_ID(N'dbo.GameSaves', N'U') IS NULL
 BEGIN
  CREATE TABLE dbo.GameSaves(
   SaveId bigint IDENTITY(1,1) PRIMARY KEY,
   SavedUtc datetime2(3) NOT NULL DEFAULT SYSUTCDATETIME(),
   DayNumber tinyint NOT NULL CHECK (DayNumber BETWEEN 1 AND 10),
   InsomniaDay tinyint NOT NULL CHECK (InsomniaDay BETWEEN 1 AND 10),
   FrequencyMHz decimal(4,1) NOT NULL CHECK (FrequencyMHz BETWEEN 87.5 AND 108.0),
   ConnectionLevel tinyint NOT NULL CHECK (ConnectionLevel<=100),
   Paranoia tinyint NOT NULL CHECK (Paranoia<=100),
   Battery tinyint NOT NULL CHECK (Battery<=100),
   CurrentSignalId nvarchar(128) NULL,
   FinalEndingId nvarchar(128) NULL,
   IsImported bit NOT NULL DEFAULT 0
  );
  CREATE TABLE dbo.ActiveFlags(
   SaveId bigint NOT NULL REFERENCES dbo.GameSaves(SaveId) ON DELETE CASCADE,
   Flag nvarchar(128) COLLATE Latin1_General_100_BIN2 NOT NULL,
   PRIMARY KEY(SaveId, Flag)
  );
  CREATE TABLE dbo.CompletedSignals(
   SaveId bigint NOT NULL REFERENCES dbo.GameSaves(SaveId) ON DELETE CASCADE,
   SignalId nvarchar(128) COLLATE Latin1_General_100_BIN2 NOT NULL,
   PRIMARY KEY(SaveId, SignalId)
  );
 END;
 COMMIT TRANSACTION;
END;";
        internal const string Insert = @"
SET NOCOUNT ON;
SET XACT_ABORT ON;
BEGIN TRANSACTION;
DECLARE @last bigint, @expected bigint = CONVERT(bigint, ?);
SELECT @last=MAX(SaveId) FROM dbo.GameSaves WITH (UPDLOCK,HOLDLOCK);
IF ISNULL(@last,0) <> @expected THROW 51001, 'Save changed in another session', 1;
INSERT dbo.GameSaves(DayNumber,InsomniaDay,FrequencyMHz,ConnectionLevel,Paranoia,Battery,CurrentSignalId,FinalEndingId,IsImported)
VALUES (CONVERT(tinyint,?),CONVERT(tinyint,?),CONVERT(decimal(4,1),?),CONVERT(tinyint,?),CONVERT(tinyint,?),CONVERT(tinyint,?),
        NULLIF(CONVERT(nvarchar(128),?),N''),NULLIF(CONVERT(nvarchar(128),?),N''),CONVERT(bit,?));
DECLARE @id bigint=CONVERT(bigint,SCOPE_IDENTITY());
INSERT dbo.ActiveFlags(SaveId,Flag)
 SELECT @id,value FROM STRING_SPLIT(CONVERT(nvarchar(max),?),N'|') WHERE value<>N'';
INSERT dbo.CompletedSignals(SaveId,SignalId)
 SELECT @id,value FROM STRING_SPLIT(CONVERT(nvarchar(max),?),N'|') WHERE value<>N'';
COMMIT TRANSACTION;
SELECT CONVERT(varchar(20),@id);";
        internal const string Latest = @"
SET NOCOUNT ON;
SELECT TOP (1) s.SaveId,s.DayNumber,s.InsomniaDay,CONVERT(varchar(10),s.FrequencyMHz),
 s.ConnectionLevel,s.Paranoia,s.Battery,ISNULL(s.CurrentSignalId,N''),ISNULL(s.FinalEndingId,N''),
 ISNULL((SELECT STRING_AGG(CONVERT(nvarchar(max),f.Flag),N'|') FROM dbo.ActiveFlags f WHERE f.SaveId=s.SaveId),N''),
 ISNULL((SELECT STRING_AGG(CONVERT(nvarchar(max),c.SignalId),N'|') FROM dbo.CompletedSignals c WHERE c.SaveId=s.SaveId),N'')
FROM dbo.GameSaves s ORDER BY s.SaveId DESC;";
        internal const string Connect = @"Driver={ODBC Driver 17 for SQL Server};Server=(localdb)\MSSQLLocalDB;Trusted_Connection=Yes;Database=master;APP=Chastota885;";
        internal const string OpenDb = "SET NOCOUNT ON; IF DB_ID(N'Chastota885') IS NULL EXEC(N'CREATE DATABASE [Chastota885]');";
        const string O = "odbc32.dll";
        [DllImport(O)] static extern short SQLAllocHandle(short type, IntPtr parent, out IntPtr handle);
        [DllImport(O)] static extern short SQLFreeHandle(short type, IntPtr handle);
        [DllImport(O)] static extern short SQLSetEnvAttr(IntPtr env,int attr,IntPtr value,int len);
        [DllImport(O,ExactSpelling=true)] static extern short SQLSetConnectAttrW(IntPtr db,int attr,IntPtr value,int len);
        [DllImport(O,CharSet=CharSet.Unicode,ExactSpelling=true)] static extern short SQLDriverConnectW(IntPtr db,IntPtr win,string conn,short len,IntPtr output,short cap,out short size,ushort mode);
        [DllImport(O)] static extern short SQLDisconnect(IntPtr db);
        [DllImport(O,ExactSpelling=true)] static extern short SQLSetStmtAttrW(IntPtr st,int attr,IntPtr value,int len);
        [DllImport(O,CharSet=CharSet.Unicode,ExactSpelling=true)] static extern short SQLExecDirectW(IntPtr st,string text,int len);
        [DllImport(O)] static extern short SQLBindParameter(IntPtr st,ushort index,short direction,short type,short sqlType,UIntPtr size,short scale,IntPtr value,IntPtr capacity,IntPtr length);
        [DllImport(O)] static extern short SQLNumResultCols(IntPtr st,out short count);
        [DllImport(O)] static extern short SQLMoreResults(IntPtr st);
        [DllImport(O)] static extern short SQLFetch(IntPtr st);
        [DllImport(O)] static extern short SQLGetData(IntPtr st,ushort col,short type,IntPtr buf,IntPtr bytes,out IntPtr len);
        [DllImport(O,ExactSpelling=true)] static extern short SQLGetDiagRecW(short type,IntPtr handle,short rec,IntPtr state,out int native,IntPtr msg,short cap,out short len);

        static void Check(short rc,short type,IntPtr handle)
        {
            if(rc==0 || rc==1) return;
            IntPtr mem=Marshal.AllocHGlobal(4096);
            try
            {
                short status=SQLGetDiagRecW(type,handle,1,mem,out int native,IntPtr.Add(mem,16),2000,out short length);
                string msg=status==0 || status==1 ? Marshal.PtrToStringUni(IntPtr.Add(mem,16)) : "ODBC "+rc;
                throw new IOException("SQL Server "+native+" "+msg);
            }
            finally { Marshal.FreeHGlobal(mem); }
        }
        static IntPtr Handle(short kind,IntPtr parent)
        {
            short rc=SQLAllocHandle(kind,parent,out IntPtr h);
            if(rc!=0 && rc!=1) throw new IOException("ODBC handle "+kind+" failed: "+rc);
            return h;
        }

        // Each command has its own statement and bound UTF-16 values. Drain all results for deferred errors.
        static string[] Query(IntPtr db,string sql,params string[] values)
        {
            IntPtr st=Handle(3,db);
            var buffers=new List<IntPtr>();
            try
            {
                Check(SQLSetStmtAttrW(st,0,(IntPtr)12,0),3,st);
                for(int i=0;i<values.Length;i++)
                {
                    string value=values[i]??"";
                    if(value.Length>3800) throw new IOException("Save field exceeds 3800 characters");
                    IntPtr p=Marshal.StringToHGlobalUni(value);
                    buffers.Add(p);
                    IntPtr length=Marshal.AllocHGlobal(IntPtr.Size);
                    buffers.Add(length);
                    Marshal.WriteIntPtr(length,(IntPtr)(value.Length*2));
                    Check(SQLBindParameter(st,(ushort)(i+1),1,-8,-9,(UIntPtr)4000,0,p,(IntPtr)((value.Length+1)*2),length),3,st);
                }
                short rc=SQLExecDirectW(st,sql,-3);
                string[] result=null;
                while(rc!=100)
                {
                    Check(rc,3,st);
                    Check(SQLNumResultCols(st,out short cols),3,st);
                    if(cols>0)
                    {
                        short fetch=SQLFetch(st);
                        if(fetch!=100)
                        {
                            Check(fetch,3,st);
                            result=new string[cols];
                            IntPtr buf=Marshal.AllocHGlobal(16384);
                            buffers.Add(buf);
                            for(int i=0;i<cols;i++)
                            {
                                Check(SQLGetData(st,(ushort)(i+1),-8,buf,(IntPtr)16384,out IntPtr len),3,st);
                                if(len.ToInt64()<0 || len.ToInt64()>16382) throw new IOException("Invalid SQL value");
                                result[i]=Marshal.PtrToStringUni(buf,len.ToInt32()/2);
                            }
                        }
                    }
                    rc=SQLMoreResults(st);
                }
                return result;
            }
            finally
            {
                SQLFreeHandle(3,st);
                foreach(var ptr in buffers) Marshal.FreeHGlobal(ptr);
            }
        }
        internal static string[] Run(string cmd,params string[] args)
        {
            IntPtr env=Handle(1,IntPtr.Zero),db=IntPtr.Zero;
            try
            {
                Check(SQLSetEnvAttr(env,200,(IntPtr)3,0),1,env);
                db=Handle(2,env);
                Check(SQLSetConnectAttrW(db,103,(IntPtr)15,0),2,db);
                Check(SQLDriverConnectW(db,IntPtr.Zero,Connect,-3,IntPtr.Zero,0,out _,0),2,db);
                Query(db,OpenDb);
                Query(db,"USE [Chastota885];");
                Query(db,Schema);
                return Query(db,cmd,args);
            }
            finally
            {
                if(db!=IntPtr.Zero){SQLDisconnect(db);SQLFreeHandle(2,db);}
                SQLFreeHandle(1,env);
            }
        }
    }

    public static class SaveSystem
    {
        static readonly CultureInfo Inv=CultureInfo.InvariantCulture;
        static long revision;
        static bool ready;
        static SaveData cached;
        public static string LastError { get; private set; }
        public static bool Ready => ready;
        public static bool HasSave => ready && cached!=null;
        static string Legacy => Path.Combine(Application.persistentDataPath,"chastota885_story2.json");
        static string Id(string x)
        {
            if(string.IsNullOrEmpty(x)) return "";
            if(x.Length>128 || x.IndexOf('|')>=0 || x.IndexOf((char)0)>=0 || x.Trim()!=x)
                throw new InvalidDataException("Invalid save identifier");
            return x;
        }
        static string Join(List<string> ids)
        {
            if(ids==null) throw new InvalidDataException("Missing list");
            var list=new List<string>();
            foreach(string x in ids) if(Id(x)!="") list.Add(x);
            return string.Join("|",list);
        }
        static List<string> Split(string s) => new List<string>(s.Split(new[]{'|'},StringSplitOptions.RemoveEmptyEntries));
        internal static string[] Parameters(SaveData d,long expected,bool imported)
        {
            if(d==null || d.currentDay<1 || d.currentDay>10 || d.insomniaDay<1 || d.insomniaDay>10 ||
                d.connection<0 || d.connection>100 || d.paranoia<0 || d.paranoia>100 || d.battery<0 || d.battery>100 ||
                float.IsNaN(d.frequency) || d.frequency<87.5f || d.frequency>108f)
                throw new InvalidDataException("Invalid progress");
            return new[]{expected.ToString(Inv),d.currentDay.ToString(Inv),d.insomniaDay.ToString(Inv),
                d.frequency.ToString("0.0",Inv),d.connection.ToString(Inv),d.paranoia.ToString(Inv),
                d.battery.ToString(Inv),Id(d.currentSignalId),Id(d.finalEndingId),imported?"1":"0",
                Join(d.activeFlags),Join(d.completedSignalIds)};
        }
        internal static SaveData Decode(string[] row)
        {
            return new SaveData{currentDay=int.Parse(row[1],Inv),insomniaDay=int.Parse(row[2],Inv),
                frequency=float.Parse(row[3],Inv),connection=int.Parse(row[4],Inv),paranoia=int.Parse(row[5],Inv),
                battery=int.Parse(row[6],Inv),currentSignalId=row[7]==""?null:row[7],finalEndingId=row[8]==""?null:row[8],
                activeFlags=Split(row[9]),completedSignalIds=Split(row[10])};
        }
        static void Store(SaveData d,bool imported)
        {
            var row=LocalSql.Run(LocalSql.Insert,Parameters(d,revision,imported));
            if(row==null) throw new IOException("No SQL confirmation");
            revision=long.Parse(row[0],Inv);
            cached=d;
        }
        static SaveData LegacyProgress()
        {
            bool found=false;
            foreach(string file in new[]{Legacy,Legacy+".bak"})
            {
                if(!File.Exists(file)) continue;
                found=true;
                try
                {
                    string json=File.ReadAllText(file);
                    if(!json.Contains("\"currentDay\"") || !json.Contains("\"completedSignalIds\"") ||
                       !json.Contains("\"activeFlags\"")) continue;
                    SaveData d=JsonUtility.FromJson<SaveData>(json);
                    if(d!=null && d.insomniaDay==0) d.insomniaDay=d.currentDay;
                    Parameters(d,0,true);
                    return d;
                }
                catch(Exception e){Debug.LogWarning(e.Message);}
            }
            if(found) throw new InvalidDataException("Старое сохранение не читается. Проверьте JSON и .bak.");
            return null;
        }
        public static bool Refresh()
        {
            ready=false; cached=null; revision=0; LastError=null;
            try
            {
                var row=LocalSql.Run(LocalSql.Latest);
                if(row!=null)
                {
                    revision=long.Parse(row[0],Inv);
                    cached=Decode(row);
                }
                else
                {
                    var legacy=LegacyProgress();
                    if(legacy!=null) Store(legacy,true);
                }
                ready=true;
                return true;
            }
            catch(Exception e)
            {
                Debug.LogError(e.ToString());
                LastError=e is InvalidDataException?e.Message:"Нет связи с MSSQL. Проверьте LocalDB и ODBC 17.";
                return false;
            }
        }
        public static bool TryLoad(GameState state)
        {
            if(!HasSave) return false;
            state.LoadFrom(cached);
            return true;
        }
        public static bool Save(GameState state)
        {
            if(!ready || state==null) return false;
            try {Store(state.ToSaveData(),false);LastError=null;return true;}
            catch(Exception e)
            {
                Debug.LogError(e.ToString());
                LastError="Не сохранено в MSSQL. Проверьте подключение и другие окна игры.";
                return false;
            }
        }
    }
}
