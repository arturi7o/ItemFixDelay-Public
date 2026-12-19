using System;
using System.IO;
using System.Reflection;
using System.Security.Cryptography;

namespace ItemDelayFix {
    internal static class BundledFiles {
        internal static string Get(string name,string fallback) {
            var assembly=Assembly.GetExecutingAssembly();
            using(var resource=assembly.GetManifestResourceStream("ItemDelayFix."+name)) {
                if(resource==null)return Path.Combine(AppDomain.CurrentDomain.BaseDirectory,fallback);
                byte[] data;using(var buffer=new MemoryStream()){resource.CopyTo(buffer);data=buffer.ToArray();}
                string digest;using(var sha=SHA256.Create())digest=BitConverter.ToString(sha.ComputeHash(data)).Replace("-","").ToLowerInvariant();
                string directory=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"ItemDelayFix","runtime",digest);
                Directory.CreateDirectory(directory);
                string path=Path.Combine(directory,name);
                if(!File.Exists(path)) {
                    string temporary=Path.Combine(directory,Guid.NewGuid().ToString("N")+".tmp");
                    try {File.WriteAllBytes(temporary,data);try{File.Move(temporary,path);}catch(IOException){if(!File.Exists(path))throw;}}
                    finally {if(File.Exists(temporary))File.Delete(temporary);}
                }
                if(!String.Equals(Engine.HashFile(path),digest,StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("Встроенный файл повреждён: "+name);
                return path;
            }
        }
    }
}
