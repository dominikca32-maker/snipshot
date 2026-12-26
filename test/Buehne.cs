// Startet ein Programm auf einem eigenen, unsichtbaren Desktop. Aufruf: Buehne.exe desk|sta Sekunden Befehl...
// desk: eigener Desktop in WinSta0 (echte Aufloesung, GETEILTE Zwischenablage); sta: eigene Window Station (eigene Zwischenablage)
using System; using System.Runtime.InteropServices; using System.Text;
static class Buehne {
  [StructLayout(LayoutKind.Sequential, CharSet=CharSet.Unicode)] struct SI { public int cb; public string r, desk, title; public int x,y,w,h,cx,cy,fill,flags; public short show, cbr2; public IntPtr r2, i, o, e; }
  [StructLayout(LayoutKind.Sequential)] struct PI { public IntPtr p, t; public int pid, tid; }
  [DllImport("user32.dll", CharSet=CharSet.Unicode, SetLastError=true)] static extern IntPtr CreateWindowStation(string n, int f, uint a, IntPtr s);
  [DllImport("user32.dll", SetLastError=true)] static extern bool SetProcessWindowStation(IntPtr h);
  [DllImport("user32.dll", CharSet=CharSet.Unicode, SetLastError=true)] static extern IntPtr CreateDesktop(string n, IntPtr d, IntPtr m, int f, uint a, IntPtr s);
  [DllImport("kernel32.dll", CharSet=CharSet.Unicode, SetLastError=true)] static extern bool CreateProcess(string a, StringBuilder c, IntPtr x, IntPtr y, bool inh, uint f, IntPtr env, string dir, ref SI si, out PI pi);
  [DllImport("kernel32.dll")] static extern uint WaitForSingleObject(IntPtr h, uint ms);
  [DllImport("kernel32.dll")] static extern bool GetExitCodeProcess(IntPtr h, out int c);
  [DllImport("kernel32.dll", SetLastError=true)] static extern IntPtr CreateJobObject(IntPtr a, string n);
  [DllImport("kernel32.dll")] static extern bool AssignProcessToJobObject(IntPtr j, IntPtr p);
  [DllImport("kernel32.dll")] static extern bool TerminateJobObject(IntPtr j, uint c);
  [DllImport("kernel32.dll")] static extern uint ResumeThread(IntPtr t);
  [DllImport("user32.dll", CharSet=CharSet.Unicode)] static extern bool GetUserObjectInformation(IntPtr h, int i, byte[] b, int n, out int need);
  static int Main(string[] a) {
    string name = "SnipTest" + System.Diagnostics.Process.GetCurrentProcess().Id, desk = name;
    if (a[0] == "sta") {
      IntPtr s = CreateWindowStation(null, 0, 0x37F, IntPtr.Zero);
      if (s == IntPtr.Zero || !SetProcessWindowStation(s)) { Console.WriteLine("Station: Fehler " + Marshal.GetLastWin32Error()); return 90; }
      byte[] nb = new byte[512]; int nl; GetUserObjectInformation(s, 2, nb, 512, out nl); desk = Encoding.Unicode.GetString(nb, 0, nl).TrimEnd('\0') + "\\Default"; name = "Default";
    } else desk = "WinSta0\\" + name;
    IntPtr d = CreateDesktop(name, IntPtr.Zero, IntPtr.Zero, 0, 0x1FF, IntPtr.Zero);
    if (d == IntPtr.Zero) { Console.WriteLine("Desktop: Fehler " + Marshal.GetLastWin32Error()); return 91; }
    StringBuilder c = new StringBuilder();
    for (int i = 2; i < a.Length; i++) c.Append(i > 2 ? " " : "").Append('"').Append(a[i]).Append('"');
    Console.WriteLine("Desktop: " + desk); SI si = new SI(); si.cb = Marshal.SizeOf(typeof(SI)); si.desk = desk; PI pi;
    if (!CreateProcess(null, c, IntPtr.Zero, IntPtr.Zero, false, 4, IntPtr.Zero, null, ref si, out pi)) { Console.WriteLine("Start: Fehler " + Marshal.GetLastWin32Error()); return 92; }
    IntPtr job = CreateJobObject(IntPtr.Zero, null);
    AssignProcessToJobObject(job, pi.p); ResumeThread(pi.t);     // am Ende wird alles beendet, was hier gestartet wurde
    uint w = WaitForSingleObject(pi.p, uint.Parse(a[1]) * 1000); int code; GetExitCodeProcess(pi.p, out code);
    TerminateJobObject(job, 1);
    if (w != 0) { Console.WriteLine("ZEIT ABGELAUFEN"); return 93; }
    return code;
  }
}
