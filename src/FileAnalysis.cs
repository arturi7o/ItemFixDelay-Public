using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;

namespace ItemDelayFix {
    public static class FileAnalysis {
        public static string Analyze(string path,Profile profile) {
            var report=new StringBuilder();
            report.AppendLine("File: "+Path.GetFullPath(path));
            report.AppendLine("Version: "+FileVersionInfo.GetVersionInfo(path).FileVersion);
            report.AppendLine("SHA256: "+Engine.HashFile(path));
            int hits=0;
            using(var stream=File.OpenRead(path))using(var reader=new BinaryReader(stream)) {
                if(stream.Length<64 || reader.ReadUInt16()!=0x5A4D)throw new InvalidDataException("Missing MZ");
                stream.Position=60;uint pe=reader.ReadUInt32();
                if(pe>stream.Length-24)throw new InvalidDataException("Invalid PE offset");
                stream.Position=pe;
                if(reader.ReadUInt32()!=0x4550)throw new InvalidDataException("Missing PE");
                ushort machine=reader.ReadUInt16(),sections=reader.ReadUInt16();
                stream.Position=pe+20;ushort optionalSize=reader.ReadUInt16();
                long table=pe+24+optionalSize;
                if(sections>96 || table+sections*40>stream.Length)throw new InvalidDataException("Invalid sections");
                report.AppendLine("Machine: 0x"+machine.ToString("X4"));
                for(int s=0;s<sections;s++) {
                    stream.Position=table+s*40;
                    string name=Encoding.ASCII.GetString(reader.ReadBytes(8)).TrimEnd('\0');
                    uint virtualSize=reader.ReadUInt32(),rva=reader.ReadUInt32(),size=reader.ReadUInt32(),offset=reader.ReadUInt32();
                    stream.Position=table+s*40+36;uint flags=reader.ReadUInt32();
                    if((flags&0x20000000)==0)continue;
                    if((ulong)offset+size>(ulong)stream.Length)throw new InvalidDataException("Section outside file");
                    report.AppendLine("Executable section: "+name+"; RVA=0x"+rva.ToString("X")+"; raw size="+size);
                    int overlap=profile.Pattern.Length-1;
                    byte[] buffer=new byte[1024*1024+overlap];
                    long consumed=0;
                    while(consumed<size) {
                        int count=(int)Math.Min(buffer.Length,(long)size-consumed);
                        stream.Position=offset+consumed;
                        int got=0;
                        while(got<count){int read=stream.Read(buffer,got,count-got);if(read==0)throw new EndOfStreamException();got+=read;}
                        foreach(int match in Matcher.Find(buffer,count,profile)) {
                            hits++;
                            if(hits<=100)report.AppendLine("Match: RVA=0x"+((long)rva+consumed+match).ToString("X")+"; file offset=0x"+((long)offset+consumed+match).ToString("X"));
                        }
                        consumed+=count==(long)size-consumed?count:count-overlap;
                    }
                }
            }
            report.AppendLine("Signature matches in executable sections: "+hits);
            report.AppendLine(hits==0?"INCOMPATIBLE: signature absent; do not apply this profile.":hits==1?"One candidate. Matching bytes alone do not confirm patch semantics.":"AMBIGUOUS: multiple matches; do not apply this profile.");
            return report.ToString();
        }
    }
}
