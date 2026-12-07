// ProtocolProbe — ferramenta de investigação SOMENTE LEITURA para o Attack Shark X11.
// Nunca escreve reports no mouse: escrever o report 0x10 trava o X11 no bootloader.
using HidSharp;

const int Vid = 0x1D57;

string cmd = args.Length > 0 ? args[0] : "list";
switch (cmd)
{
    case "list": List(); break;
    case "listen": Listen(args.Length > 1 ? int.Parse(args[1]) : 30); break;
    default: Console.WriteLine("uso: list | listen [segundos]"); break;
}

static IEnumerable<HidDevice> Devices() => DeviceList.Local.GetHidDevices(Vid);

static string Pages(HidDevice d)
{
    try
    {
        var rd = d.GetReportDescriptor();
        return string.Join(",", rd.DeviceItems.SelectMany(i => i.Usages.GetAllValues())
            .Select(u => $"{u >> 16:X2}:{u & 0xFFFF:X2}").Distinct());
    }
    catch (Exception e) { return "descr? " + e.GetType().Name; }
}

static void List()
{
    foreach (var d in Devices())
        Console.WriteLine($"PID={d.ProductID:X4} in={d.GetMaxInputReportLength()} out={d.GetMaxOutputReportLength()} feat={d.GetMaxFeatureReportLength()} usages=[{Pages(d)}]\n   {d.DevicePath}");
}

static void Listen(int seconds)
{
    var until = DateTime.Now.AddSeconds(seconds);
    var tasks = new List<Task>();
    var open = new System.Collections.Concurrent.ConcurrentDictionary<string, bool>();
    while (DateTime.Now < until)
    {
        var present = Devices().Where(d => d.GetMaxInputReportLength() > 0 && Pages(d) is var p && !p.Contains("01:02") && !p.Contains("01:06")).ToList();
        foreach (var gone in open.Keys.Except(present.Select(d => d.DevicePath)))
            if (open.TryRemove(gone, out _)) Console.WriteLine($"{DateTime.Now:HH:mm:ss.fff} SAIU {gone}");
        foreach (var d in present.Where(d => open.TryAdd(d.DevicePath, true)))
        {
            Console.WriteLine($"{DateTime.Now:HH:mm:ss.fff} ENTROU PID={d.ProductID:X4} [{Pages(d)}]");
            tasks.Add(StartReader(d, until, open));
        }
        Thread.Sleep(1000);
    }
    Task.WaitAll(tasks.ToArray());
}

static Task StartReader(HidDevice d, DateTime until, System.Collections.Concurrent.ConcurrentDictionary<string, bool> open)
{
        return Task.Run(() =>
        {
            string tag = $"{d.ProductID:X4} [{Pages(d)}]";
            try
            {
                using var s = d.Open();
                s.ReadTimeout = 500;
                var buf = new byte[d.GetMaxInputReportLength()];
                while (DateTime.Now < until)
                {
                    try
                    {
                        int n = s.Read(buf, 0, buf.Length);
                        Console.WriteLine($"{DateTime.Now:HH:mm:ss.fff} {tag} {Convert.ToHexString(buf, 0, n)}");
                    }
                    catch (TimeoutException) { }
                }
            }
            catch (Exception e) { Console.WriteLine($"{DateTime.Now:HH:mm:ss.fff} {tag} fechou: {e.GetType().Name} {e.Message}"); }
            finally { open.TryRemove(d.DevicePath, out _); }
        });
}
