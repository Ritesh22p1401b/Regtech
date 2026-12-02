using System;
static class Program
{
    static int Main(string[] args)
    {
        try
        {
            if (args.Length > 0 && args[0] == "setup") Setup.Run();
            else return Checks.Run();
            return 0;
        }
        catch (Exception ex) { Console.WriteLine("FATAL: " + ex.Message); return 2; }
    }
}
