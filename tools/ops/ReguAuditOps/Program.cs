using System;
using System.Collections.Generic;
using System.Data.Entity;
using System.Data.SqlClient;
using System.IO;
using System.Linq;
using Regtech.Infrastructure.Auditing;
using Regtech.Infrastructure.Evidence;
using Regtech.Infrastructure.Persistence;

namespace Regtech.Ops
{
    /// <summary>
    /// ReguAuditOps verify: recomputes the audit hash chain and re-hashes every stored evidence original and library source against
    /// the database. Read-only. Exit code 0 = everything matches, 1 = a problem was found, 2 = usage or connection error.
    /// Prints identifiers, counts and hashes only: never file names, document text or connection strings.
    /// </summary>
    internal static class Program
    {
        private static int Main(string[] args)
        {
            try
            {
                var options = Options.Parse(args);
                if (options == null) return Usage();
                return options.Command == "verify" ? Verify(options) : Usage();
            }
            catch (SqlException ex)
            {
                Console.Error.WriteLine("Database error " + ex.Number + ": " + ex.Message);
                return 2;
            }
        }

        private static int Usage()
        {
            Console.Error.WriteLine(
                "Usage: ReguAuditOps verify --server <sql server> --database <name> [--evidence <folder>] [--library <folder>]\n" +
                "  Windows authentication only (the account running the tool needs read access to the database and stores).\n" +
                "  Omitting --evidence or --library skips that store and says so.");
            return 2;
        }

        private static int Verify(Options o)
        {
            var cs = new SqlConnectionStringBuilder
            {
                DataSource = o.Server,
                InitialCatalog = o.Database,
                IntegratedSecurity = true,
                ApplicationName = "ReguAuditOps",
                ApplicationIntent = ApplicationIntent.ReadOnly
            }.ConnectionString;

            // Fail clearly (exit 2) when the database cannot be opened, before EF reports it as "every migration pending".
            using (var probe = new SqlConnection(cs)) probe.Open();

            var problems = 0;
            using (var db = new ReguAuditDbContext(cs))
            {
                var pending = ReguAuditMigrator.Create(cs).GetPendingMigrations().ToList();
                Console.WriteLine("Database " + o.Database + ": " + (pending.Count == 0 ? "schema up to date" : pending.Count + " pending migration(s): " + string.Join(", ", pending)));

                var chain = AuditChainVerifier.Verify(db);
                if (chain.IsIntact)
                {
                    Console.WriteLine("Audit chain: intact, " + chain.EventsChecked + " events.");
                }
                else
                {
                    problems++;
                    Console.WriteLine("Audit chain: BROKEN at event " + chain.FirstBrokenEventId + " (" + chain.Reason + "), after " + chain.EventsChecked + " events.");
                }

                problems += o.Evidence == null ? Skipped("Evidence") : VerifyEvidence(db, o.Evidence);
                problems += o.Library == null ? Skipped("Library") : VerifyLibrary(db, o.Library);
            }

            Console.WriteLine(problems == 0 ? "RESULT: OK" : "RESULT: " + problems + " PROBLEM(S)");
            return problems == 0 ? 0 : 1;
        }

        private static int Skipped(string store)
        {
            Console.WriteLine(store + " store: not checked (no folder given).");
            return 0;
        }

        private static int VerifyEvidence(ReguAuditDbContext db, string root)
        {
            if (!Directory.Exists(root))
            {
                Console.WriteLine("Evidence store: folder not found.");
                return 1;
            }
            var store = new LocalFileEvidenceStore(root);
            var files = db.EvidenceFiles.AsNoTracking().Select(f => new { f.Id, f.StorageKey, f.Sha256, f.SizeBytes }).ToList();
            int ok = 0, missing = 0, altered = 0;
            var known = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var f in files)
            {
                var path = store.GetLocalPath(f.StorageKey);
                known.Add(Path.GetFullPath(path));
                if (!File.Exists(path))
                {
                    missing++;
                    Console.WriteLine("  MISSING evidence file " + f.Id);
                    continue;
                }
                string hash;
                long size;
                using (var stream = store.OpenRead(f.StorageKey))
                {
                    size = stream.Length;
                    hash = LocalFileEvidenceStore.HashOf(stream);
                }
                if (size != f.SizeBytes || !string.Equals(hash, f.Sha256, StringComparison.OrdinalIgnoreCase))
                {
                    altered++;
                    Console.WriteLine("  ALTERED evidence file " + f.Id + " (recorded " + f.Sha256 + ", now " + hash + ")");
                    continue;
                }
                ok++;
            }

            // Orphans: objects in the store that no row records (an interrupted upload, or another database sharing the folder).
            var orphans = Directory.EnumerateFiles(root, "*.bin", SearchOption.AllDirectories).Count(p => !known.Contains(Path.GetFullPath(p)));
            Console.WriteLine("Evidence store: " + files.Count + " recorded, " + ok + " match, " + missing + " missing, " + altered + " altered; " +
                orphans + " unrecorded object(s) (not an integrity failure; investigate if unexpected).");
            return missing + altered;
        }

        private static int VerifyLibrary(ReguAuditDbContext db, string root)
        {
            if (!Directory.Exists(root))
            {
                Console.WriteLine("Library store: folder not found.");
                return 1;
            }
            var full = Path.GetFullPath(root).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
            var versions = db.DocumentVersions.AsNoTracking().Where(v => v.StoredFileName != null)
                .Select(v => new { v.Id, v.StoredFileName, v.FileSha256 }).ToList();
            int ok = 0, problems = 0;
            foreach (var v in versions)
            {
                var path = Path.GetFullPath(Path.Combine(full, v.StoredFileName));
                if (!path.StartsWith(full, StringComparison.OrdinalIgnoreCase) || !File.Exists(path))
                {
                    problems++;
                    Console.WriteLine("  MISSING library source for version " + v.Id);
                    continue;
                }
                string hash;
                using (var stream = File.OpenRead(path)) hash = LocalFileEvidenceStore.HashOf(stream);
                if (!string.Equals(hash, v.FileSha256, StringComparison.OrdinalIgnoreCase))
                {
                    problems++;
                    Console.WriteLine("  ALTERED library source for version " + v.Id);
                    continue;
                }
                ok++;
            }
            Console.WriteLine("Library store: " + versions.Count + " recorded, " + ok + " match, " + problems + " missing or altered.");
            return problems;
        }

        private sealed class Options
        {
            public string Command { get; private set; }
            public string Server { get; private set; }
            public string Database { get; private set; }
            public string Evidence { get; private set; }
            public string Library { get; private set; }

            public static Options Parse(string[] args)
            {
                if (args.Length == 0) return null;
                var o = new Options { Command = args[0].ToLowerInvariant() };
                for (var i = 1; i < args.Length; i++)
                {
                    if (i + 1 >= args.Length) return null;
                    var value = args[++i];
                    switch (args[i - 1].ToLowerInvariant())
                    {
                        case "--server": o.Server = value; break;
                        case "--database": o.Database = value; break;
                        case "--evidence": o.Evidence = Environment.ExpandEnvironmentVariables(value); break;
                        case "--library": o.Library = Environment.ExpandEnvironmentVariables(value); break;
                        default: return null;
                    }
                }
                return string.IsNullOrWhiteSpace(o.Server) || string.IsNullOrWhiteSpace(o.Database) ? null : o;
            }
        }
    }
}
