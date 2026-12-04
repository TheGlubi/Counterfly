using System;
using System.Runtime.InteropServices;

namespace FlyWireArena {
// Process-local WDDM accounting for adapter zero (the machine's primary adapter).
internal sealed class VideoMemory : IDisposable {
    [StructLayout(LayoutKind.Sequential)] struct MemoryInfo {public ulong Budget,Current,Available,Reserved;}
    [DllImport("dxgi.dll")] static extern int CreateDXGIFactory1(ref Guid id,out IntPtr factory);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int EnumAdapter(IntPtr self,uint index,out IntPtr adapter);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int Query(IntPtr self,uint node,uint segment,out MemoryInfo info);
    IntPtr adapter3;Query query;
    public ulong? LocalPeak,NonLocalPeak;public int Samples;
    static T Method<T>(IntPtr instance,int slot) where T:class {
        var address=Marshal.ReadIntPtr(Marshal.ReadIntPtr(instance),slot*IntPtr.Size);
        return Marshal.GetDelegateForFunctionPointer(address,typeof(T)) as T;
    }
    public VideoMemory(){
        IntPtr factory=IntPtr.Zero,adapter=IntPtr.Zero;
        try{
            Guid factoryId=new Guid("770aae78-f26f-4dba-a829-253c83d1b387"),adapterId=new Guid("645967a4-1392-4310-a798-8053ce3e93fd");
            if(CreateDXGIFactory1(ref factoryId,out factory)<0)return;
            if(Method<EnumAdapter>(factory,7)(factory,0,out adapter)<0)return;
            if(Marshal.QueryInterface(adapter,ref adapterId,out adapter3)<0)return;
            query=Method<Query>(adapter3,14);
        } catch(DllNotFoundException){}catch(EntryPointNotFoundException){}
        finally{if(adapter!=IntPtr.Zero)Marshal.Release(adapter);if(factory!=IntPtr.Zero)Marshal.Release(factory);}
    }
    public void Sample(){
        if(query==null)return;MemoryInfo local,other;
        if(query(adapter3,0,0,out local)>=0 && query(adapter3,0,1,out other)>=0){
            LocalPeak=Math.Max(LocalPeak??0,local.Current);NonLocalPeak=Math.Max(NonLocalPeak??0,other.Current);Samples++;
        }
    }
    public void Dispose(){if(adapter3!=IntPtr.Zero){Marshal.Release(adapter3);adapter3=IntPtr.Zero;}query=null;}
}
}
