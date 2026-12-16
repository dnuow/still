using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

internal interface IStorage {
    bool Exists(string name);
    string[] ReadLines(string name);
    void WriteLines(string name,IEnumerable<string> lines);
    string ReadText(string name);
    void WriteText(string name,string text);
    byte[] ReadBytes(string name);
    void WriteBytes(string name,byte[] bytes);
    void Delete(string name);
    string[] List();
}

internal sealed class DiskStorage:IStorage {
    readonly string root;
    public DiskStorage(string directory){root=directory;}
    string PathOf(string name){return Path.Combine(root,name);}
    public bool Exists(string name){return File.Exists(PathOf(name));}
    public string[] ReadLines(string name){
        try{return File.ReadAllLines(PathOf(name));}catch(Exception){return new string[0];}
    }
    public void WriteLines(string name,IEnumerable<string> lines){
        Directory.CreateDirectory(root);
        File.WriteAllLines(PathOf(name),lines);
    }
    public string ReadText(string name){
        return File.ReadAllText(PathOf(name));
    }
    public void WriteText(string name,string text){
        Directory.CreateDirectory(root);
        File.WriteAllText(PathOf(name),text);
    }
    public byte[] ReadBytes(string name){
        return File.ReadAllBytes(PathOf(name));
    }
    public void WriteBytes(string name,byte[] bytes){
        Directory.CreateDirectory(root);
        File.WriteAllBytes(PathOf(name),bytes);
    }
    public void Delete(string name){
        string p=PathOf(name);
        if(File.Exists(p))File.Delete(p);
    }
    public string[] List(){
        if(!Directory.Exists(root))return new string[0];
        return Directory.GetFiles(root).Select(Path.GetFileName).ToArray();
    }
}

internal sealed class MemoryStorage:IStorage {
    readonly object gate=new object();
    readonly Dictionary<string,byte[]> blobs=new Dictionary<string,byte[]>(StringComparer.OrdinalIgnoreCase);
    static readonly Encoding utf8=new UTF8Encoding(false);
    public int Count{get{lock(gate)return blobs.Count;}}
    public void Clear(){lock(gate)blobs.Clear();}
    public bool Exists(string name){lock(gate)return blobs.ContainsKey(name);}
    public string[] ReadLines(string name){
        string text=ReadText(name);
        if(text==null)return new string[0];
        if(text.Length==0)return new string[0];
        return text.Replace("\r\n","\n").Replace("\r","\n").Split('\n');
    }
    public void WriteLines(string name,IEnumerable<string> lines){
        WriteText(name,String.Join("\r\n",lines));
    }
    public string ReadText(string name){
        byte[] raw=ReadBytes(name);
        return raw==null?null:utf8.GetString(raw);
    }
    public void WriteText(string name,string text){
        WriteBytes(name,utf8.GetBytes(text??""));
    }
    public byte[] ReadBytes(string name){
        lock(gate){
            byte[] raw;
            if(!blobs.TryGetValue(name,out raw))return null;
            var copy=new byte[raw.Length];
            Buffer.BlockCopy(raw,0,copy,0,raw.Length);
            return copy;
        }
    }
    public void WriteBytes(string name,byte[] bytes){
        var copy=bytes==null?new byte[0]:new byte[bytes.Length];
        if(bytes!=null&&bytes.Length>0)Buffer.BlockCopy(bytes,0,copy,0,bytes.Length);
        lock(gate)blobs[name]=copy;
    }
    public void Delete(string name){lock(gate)blobs.Remove(name);}
    public string[] List(){lock(gate)return blobs.Keys.ToArray();}
}
