using System.IO;
using GridSketch;

internal static class RecentFileChecks
{
    public static void Run(string directory)
    {
        var path=Path.Combine(directory,"recent-lock-"+Guid.NewGuid().ToString("N")+".json");
        try
        {
            File.WriteAllText(path,"[]"); var history=new RecentFiles(path);
            // Hold an ordinary reader that does not allow replacing/deleting the file.
            var reader=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read);
            var release=Task.Run(()=> { Thread.Sleep(80); reader.Dispose(); });
            bool saved;
            try { saved=history.Remember(Path.Combine(directory,"first.gridsketch")); }
            finally { release.GetAwaiter().GetResult(); reader.Dispose(); }
            if(!saved || new RecentFiles(path).Entries.Count!=1) throw new Exception("Transient history lock was not retried successfully");
            string previous=File.ReadAllText(path);
            using(var permanent=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read))
            {
                if(history.Remember(Path.Combine(directory,"second.gridsketch"))) throw new Exception("Permanent history lock must report failure");
                if(File.ReadAllText(path)!=previous) throw new Exception("Failed replacement must preserve previous history");
            }
            if(Directory.EnumerateFiles(directory,Path.GetFileName(path)+".*.tmp").Any()) throw new Exception("Failed history replacement leaked temporary files");
            Console.WriteLine("PASS: Recent-file replacement retries transient locks, reports persistent failure and preserves old history");
        }
        finally { if(File.Exists(path)) File.Delete(path); }
    }
}
