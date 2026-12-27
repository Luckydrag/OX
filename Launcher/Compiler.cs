#nullable disable
using System;
using System.Runtime.InteropServices;
using System.Diagnostics;
using System.Collections.Generic;
using System.Text.RegularExpressions;
internal static class R4CompilerPlacement {
 [DllImport("kernel32.dll")] static extern IntPtr OpenThread(uint access,bool inherit,uint id);
 [DllImport("kernel32.dll")] static extern uint GetProcessIdOfThread(IntPtr thread);
 [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);
 [DllImport("kernel32.dll")] static extern int GetThreadDescription(IntPtr h,out IntPtr text);
 [DllImport("kernel32.dll")] static extern IntPtr LocalFree(IntPtr p);
 [DllImport("kernel32.dll")] static extern bool GetSystemCpuSetInformation(IntPtr data, uint length, out uint size, IntPtr process, uint flags);
 [DllImport("kernel32.dll")] static extern bool GetThreadSelectedCpuSets(IntPtr thread,[Out] uint[] ids,uint count,out uint required);
 [DllImport("kernel32.dll")] static extern bool SetThreadSelectedCpuSets(IntPtr thread,uint[] ids,uint count);
 public static uint[] EfficiencySets(){
   uint bytes;
   GetSystemCpuSetInformation(IntPtr.Zero,0,out bytes,IntPtr.Zero,0);
   if(bytes<32||bytes>1048576)return Array.Empty<uint>();
   var p=Marshal.AllocHGlobal((int)bytes);
   try {
    uint size;
    if(!GetSystemCpuSetInformation(p,bytes,out size,IntPtr.Zero,0)||size>bytes)return Array.Empty<uint>();
    int min=256,max=-1;
    var ids=new List<uint>();
    for(int offset=0;offset+8<=size;){
      int n=Marshal.ReadInt32(p,offset);
      if(n<8||offset+n>size)return Array.Empty<uint>();
      if(n>=32&&Marshal.ReadInt32(p,offset+4)==0) {
        if(Marshal.ReadInt16(p,offset+12)!=0)return Array.Empty<uint>();
        int ec=Marshal.ReadByte(p,offset+18);
        if(ec<min){min=ec;ids.Clear();}
        max=Math.Max(max,ec);
        // Exclude allocated and real-time sets. Windows can park and unpark a candidate.
        if(ec==min && (Marshal.ReadByte(p,offset+19)&10)==0)ids.Add((uint)Marshal.ReadInt32(p,offset+8));
      }
      offset+=n;
    }
    return max>min && ids.Count>=2?ids.ToArray():Array.Empty<uint>();
   }finally{Marshal.FreeHGlobal(p);}
 }
 public static string Place(Process process,uint id){
   if(process.HasExited)return "stopped";
   int seen=0,set=0,active=0,failed=0;
   var selected=new uint[2];var pool=EfficiencySets();
   if(pool.Length<2)return "no eligible sets";
   var ids=new uint[]{pool[0],pool[pool.Length-1]};
   foreach(ProcessThread t in process.Threads){
    var h=OpenThread(0x800|0x400,false,(uint)t.Id);
    if(h==IntPtr.Zero)continue;
    try {
     if(GetProcessIdOfThread(h)!=(uint)process.Id)continue;
     IntPtr text;
     if(GetThreadDescription(h,out text)<0 || text==IntPtr.Zero)continue;
     string name;
     try {name=Marshal.PtrToStringUni(text);} finally {LocalFree(text);}
     if(name==null || !Regex.IsMatch(name,@"\AD3D Background Thread [0-9]+\z"))continue;
     seen++;
     uint required;
     if(!GetThreadSelectedCpuSets(h,selected,2,out required)){failed++;continue;}
     if(required==2 && selected[0]==ids[0] && selected[1]==ids[1]){active++;continue;}
     if(required!=0)continue;
     if(!SetThreadSelectedCpuSets(h,ids,2)){failed++;continue;}
     if(GetThreadSelectedCpuSets(h,selected,2,out required)&&required==2&&selected[0]==ids[0]&&selected[1]==ids[1]){set++;active++;}else{failed++;}
    }finally{CloseHandle(h);}
   }
   return "id="+ids[0]+","+ids[1]+" seen="+seen+" assigned="+set+" active="+active+" failed="+failed;
 }
}