using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

namespace SonaBar.WindowsIntegration;

internal static class ClipboardPublisher
{
    [ThreadStatic] private static nint owner;
    internal static bool TryPublish(DataObject data)
    {
        var source=(IDataObject)data;
        var supported=new[]{DataFormats.UnicodeText,DataFormats.Text,DataFormats.StringFormat,DataFormats.Html,DataFormats.Rtf,DataFormats.FileDrop,DataFormats.Bitmap,"System.Drawing.Bitmap","FileName","FileNameW"};
        if(source.GetFormats(false).Except(supported).Any()) return false;
        if(owner==0)owner=CreateWindowEx(0,"STATIC","SonaBar clipboard",0,0,0,0,0,new nint(-3),0,0,0);
        if(owner==0||!OpenClipboard(owner))throw new ExternalException("Clipboard is busy.");
        try
        {
            if(!EmptyClipboard())throw new ExternalException("Clipboard could not be opened for writing.");
            if(source.GetData(DataFormats.UnicodeText,true) is string text) Put(13,Encoding.Unicode.GetBytes(text+"\0"));
            foreach(var format in new[]{DataFormats.Html,DataFormats.Rtf})
                {
                    var value=source.GetData(format,false);
                    if(value is string rich)Put(RegisterClipboardFormat(format),Encoding.UTF8.GetBytes(rich+"\0"));
                    else if(value is MemoryStream raw)Put(RegisterClipboardFormat(format),raw.ToArray());
                }
            if(source.GetData(DataFormats.FileDrop,false) is string[] files)
            {
                var names=Encoding.Unicode.GetBytes(string.Join('\0',files)+"\0\0");
                var bytes=new byte[20+names.Length];BitConverter.GetBytes(20).CopyTo(bytes,0);BitConverter.GetBytes(1).CopyTo(bytes,16);names.CopyTo(bytes,20);Put(15,bytes);
            }
            if(source.GetData(DataFormats.Bitmap,true) is System.Drawing.Bitmap bitmap)
            {
                var handle=bitmap.GetHbitmap();
                if(SetClipboardData(2,handle)==0){DeleteObject(handle);throw new ExternalException("Clipboard image publication failed.");}
            }
            return true;
        }
        finally{CloseClipboard();}
    }
    internal static string[] ReadFiles()
    {
        var opened=false;
        for(var attempt=0;attempt<10&&!opened;attempt++){opened=OpenClipboard(owner);if(!opened)Thread.Sleep(10);}
        if(!opened)throw new ExternalException("Clipboard is busy.");
        try
        {
            var handle=GetClipboardData(15);if(handle==0)return [];
            var count=DragQueryFile(handle,uint.MaxValue,null,0);var files=new List<string>();
            for(uint index=0;index<count;index++){var size=DragQueryFile(handle,index,null,0);var buffer=new StringBuilder(checked((int)size+1));DragQueryFile(handle,index,buffer,size+1);files.Add(buffer.ToString());}
            return files.ToArray();
        }
        finally{CloseClipboard();}
    }
    [DllImport("shell32.dll",CharSet=CharSet.Unicode)] private static extern uint DragQueryFile(nint handle,uint index,StringBuilder? path,uint count);
    internal static System.Drawing.Bitmap? ReadBitmap()
    {
        var opened=false;
        for(var attempt=0;attempt<10&&!opened;attempt++){opened=OpenClipboard(owner);if(!opened)Thread.Sleep(10);}
        if(!opened)throw new ExternalException("Clipboard is busy.");
        try{var handle=GetClipboardData(2);return handle==0?null:System.Drawing.Image.FromHbitmap(handle);}
        finally{CloseClipboard();}
    }
    internal static string ReadRichText(string format) => Encoding.UTF8.GetString(ReadRichBytes(format)).TrimEnd('\0');
    internal static string ReadUnicodeText() => Encoding.Unicode.GetString(ReadBytes(13)).TrimEnd('\0');
    internal static byte[] ReadRichBytes(string format) => ReadBytes(RegisterClipboardFormat(format));
    private static byte[] ReadBytes(uint format)
    {
        var opened=false;
        for(var attempt=0;attempt<10&&!opened;attempt++){opened=OpenClipboard(owner);if(!opened)Thread.Sleep(10);}
        if(!opened)throw new ExternalException("Clipboard is busy.");
        try
        {
            var handle=GetClipboardData(format);
            if(handle==0)return [];
            var pointer=GlobalLock(handle);if(pointer==0)throw new ExternalException("Clipboard data unavailable.");
            try{var bytes=new byte[checked((int)GlobalSize(handle))];Marshal.Copy(pointer,bytes,0,bytes.Length);return bytes;}
            finally{GlobalUnlock(handle);}
        }
        finally{CloseClipboard();}
    }
    [DllImport("user32.dll")] private static extern nint GetClipboardData(uint format);
    [DllImport("kernel32.dll")] private static extern nuint GlobalSize(nint handle);
    private static void Put(uint format,byte[] bytes)
    {
        var memory=GlobalAlloc(0x42,(nuint)bytes.Length);
        if(memory==0)throw new OutOfMemoryException();
        var pointer=GlobalLock(memory);
        if(pointer==0){GlobalFree(memory);throw new ExternalException("Clipboard allocation failed.");}
        Marshal.Copy(bytes,0,pointer,bytes.Length);GlobalUnlock(memory);
        if(SetClipboardData(format,memory)==0){GlobalFree(memory);throw new ExternalException("Clipboard publication failed.");}
    }
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] private static extern nint CreateWindowEx(uint ex,string cls,string title,uint style,int x,int y,int w,int h,nint parent,nint menu,nint instance,nint param);
    [DllImport("user32.dll")] private static extern bool OpenClipboard(nint owner);
    [DllImport("user32.dll")] private static extern bool CloseClipboard();
    [DllImport("user32.dll")] private static extern bool EmptyClipboard();
    [DllImport("user32.dll")] private static extern nint SetClipboardData(uint format,nint data);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] private static extern uint RegisterClipboardFormat(string name);
    [DllImport("kernel32.dll")] private static extern nint GlobalAlloc(uint flags,nuint bytes);
    [DllImport("kernel32.dll")] private static extern nint GlobalLock(nint handle);
    [DllImport("kernel32.dll")] private static extern bool GlobalUnlock(nint handle);
    [DllImport("kernel32.dll")] private static extern nint GlobalFree(nint handle);
    [DllImport("gdi32.dll")] private static extern bool DeleteObject(nint handle);
}
