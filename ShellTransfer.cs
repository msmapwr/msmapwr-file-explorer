using System.Runtime.InteropServices;

namespace MFE;

// Delegate collision handling, cancellation, and cross-volume moves to the Windows Shell.
internal static class ShellTransfer
{
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct FileOperation
    {
        public nint Owner;
        public uint Function;
        public string Sources;
        public string Destination;
        public ushort Flags;
        [MarshalAs(UnmanagedType.Bool)] public bool Aborted;
        public nint Mappings;
        public nint ProgressTitle;
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern int SHFileOperationW(ref FileOperation operation);

    public static Task<bool> Run(string[] paths, string destination, bool move)
    {
        var result = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var worker = new Thread(() =>
        {
            try
            {
                var operation = new FileOperation
                {
                    Function = move ? 1u : 2u, // FO_MOVE / FO_COPY
                    Sources = string.Join('\0', paths) + '\0',
                    Destination = destination + '\0'
                };
                int code = SHFileOperationW(ref operation);
                if (code != 0 && !operation.Aborted)
                    throw new System.IO.IOException($"Windows Shell 返回错误 0x{code:X}。");
                result.SetResult(!operation.Aborted);
            }
            catch (Exception error) { result.SetException(error); }
        });
        worker.SetApartmentState(ApartmentState.STA);
        worker.Start();
        return result.Task;
    }
}
