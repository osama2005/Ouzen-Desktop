using System.Runtime.InteropServices;

namespace Ouzen.Files;

/// <summary>Native Windows Recycle Bin operation. No permanent DeleteFile fallback.</summary>
internal static class RecycleFile
{
    // Microsoft IFileOperation::SetOperationFlags: recycle rather than permanent delete,
    // preserve shell undo, and do not suppress native warnings or cancellation dialogs.
    const uint FOF_ALLOWUNDO=0x0040, FOF_WANTNUKEWARNING=0x4000, FOFX_RECYCLEONDELETE=0x00080000;
    [ComImport,Guid("43826D1E-E718-42EE-BC55-A1E261C37BFE"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IShellItem {}
    [ComImport,Guid("947AAB5F-0A5C-4C13-B4D6-4BF7836FC9F8"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IFileOperation
    {
        [PreserveSig] int Advise(nint sink,out uint cookie);
        [PreserveSig] int Unadvise(uint cookie);
        [PreserveSig] int SetOperationFlags(uint flags);
        [PreserveSig] int SetProgressMessage(nint message);
        [PreserveSig] int SetProgressDialog(nint dialog);
        [PreserveSig] int SetProperties(nint properties);
        [PreserveSig] int SetOwnerWindow(nint window);
        [PreserveSig] int ApplyPropertiesToItem(nint item);
        [PreserveSig] int ApplyPropertiesToItems(nint items);
        [PreserveSig] int RenameItem(nint item,nint name,nint sink);
        [PreserveSig] int RenameItems(nint items,nint name);
        [PreserveSig] int MoveItem(nint item,nint destination,nint name,nint sink);
        [PreserveSig] int MoveItems(nint items,nint destination);
        [PreserveSig] int CopyItem(nint item,nint destination,nint name,nint sink);
        [PreserveSig] int CopyItems(nint items,nint destination);
        [PreserveSig] int DeleteItem(IShellItem item,nint sink);
        [PreserveSig] int DeleteItems(nint items);
        [PreserveSig] int NewItem(nint destination,uint attrs,nint name,nint template,nint sink);
        [PreserveSig] int PerformOperations();
        [PreserveSig] int GetAnyOperationsAborted([MarshalAs(UnmanagedType.Bool)]out bool aborted);
    }
    [DllImport("shell32.dll",CharSet=CharSet.Unicode,PreserveSig=true)]
    static extern int SHCreateItemFromParsingName(string path,nint bindContext,ref Guid iid,out IShellItem item);
    static readonly Guid ClassId=new("3AD05575-8857-4850-9277-11B85BDB8E09");
    static readonly Guid ShellItem=new("43826D1E-E718-42EE-BC55-A1E261C37BFE");
    internal static Task SendAsync(string path,nint owner)
    {
        if(!OperatingSystem.IsWindows())throw new PlatformNotSupportedException();
        var completion=new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var thread=new Thread(()=>{
            object? op=null;IShellItem? item=null;
            try{
                string local=LocalFileManager.RequirePath(path,false);
                var drive=new DriveInfo(System.IO.Path.GetPathRoot(local)!);
                if(drive.DriveType!=DriveType.Fixed)
                    throw new IOException("Recycle is limited to regular files on local fixed drives.");
                var iid=ShellItem;
                Marshal.ThrowExceptionForHR(SHCreateItemFromParsingName(local,0,ref iid,out item));
                op=Activator.CreateInstance(Type.GetTypeFromCLSID(ClassId,true)!);
                var operation=(IFileOperation)(op??throw new IOException("Windows Recycle Bin unavailable."));
                Marshal.ThrowExceptionForHR(operation.SetOwnerWindow(owner));
                Marshal.ThrowExceptionForHR(operation.SetOperationFlags(FOF_ALLOWUNDO|FOF_WANTNUKEWARNING|FOFX_RECYCLEONDELETE));
                Marshal.ThrowExceptionForHR(operation.DeleteItem(item!,0));
                Marshal.ThrowExceptionForHR(operation.PerformOperations());
                Marshal.ThrowExceptionForHR(operation.GetAnyOperationsAborted(out bool aborted));
                if(aborted||File.Exists(local))throw new OperationCanceledException("The shell did not complete the recycle operation.");
                completion.TrySetResult();
            }catch(Exception error){completion.TrySetException(error);}
            finally{
                if(item!=null&&Marshal.IsComObject(item))Marshal.FinalReleaseComObject(item);
                if(op!=null&&Marshal.IsComObject(op))Marshal.FinalReleaseComObject(op);
            }
        }){IsBackground=true,Name="Ouzen Recycle Bin"};
        thread.SetApartmentState(ApartmentState.STA);thread.Start();return completion.Task;
    }
}
