using System.Runtime.InteropServices;
namespace Titan.Hands;
public static class Selection
{
    [DllImport("user32")]static extern bool OpenClipboard(nint w);
    [DllImport("user32")]static extern bool CloseClipboard();
    [DllImport("user32")]static extern nint GetClipboardData(uint format);
    [DllImport("kernel32")]static extern nint GlobalLock(nint h);
    [DllImport("kernel32")]static extern bool GlobalUnlock(nint h);
    [DllImport("kernel32")]static extern nuint GlobalSize(nint h);
    public static bool Protected()
    {
        try{return Uia.Auto.GetFocusedElement()?.CurrentIsPassword!=0;}
        catch{return true;}
    }
    public static string? Copy()
    {
        if(Protected()||!OpenClipboard(0))return null;
        try{
            var h=GetClipboardData(13);
            if(h==0||GlobalSize(h) is <2 or >64000)return null;
            var p=GlobalLock(h);if(p==0)return null;
            try{return Marshal.PtrToStringUni(p,(int)GlobalSize(h)/2)?.Split('\0')[0].Trim();}
            finally{GlobalUnlock(h);}
        }finally{CloseClipboard();}
    }
    public static Task<string?> Selected(nint handle)
    {
        var t=new TaskCompletionSource<string?>(TaskCreationOptions.RunContinuationsAsynchronously);
        var worker=new Thread(()=>{
            try{
                dynamic shell=Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application")!)!;
                foreach(dynamic w in shell.Windows()){
                    if((long)w.HWND!=handle.ToInt64())continue;
                    dynamic all=w.Document.SelectedItems();
                    if(all.Count==1){string file=all.Item(0).Path;
                        if(Path.IsPathFullyQualified(file)&&!file.StartsWith(@"\\")&&File.Exists(file)&&!File.GetAttributes(file).HasFlag(FileAttributes.ReparsePoint))
                            t.TrySetResult(file);}
                    break;
                }
            }catch(Exception){}finally{t.TrySetResult(null);}
        }){IsBackground=true};
        worker.SetApartmentState(ApartmentState.STA);worker.Start();return t.Task.WaitAsync(TimeSpan.FromSeconds(4));
    }
}