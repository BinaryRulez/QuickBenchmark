using System;
using System.Collections.Generic;
using System.Linq;
using QuickBenchmark.Core;

namespace QuickBenchmark.Checkup
{
    internal static class Judge
    {
        public static List<Finding> Judgements(PcFacts f, DateTime today)
        {
            List<Finding> list = new List<Finding>();
            foreach (DriveFacts item in f.Drives.Where((DriveFacts d) => d.Unhealthy))
            {
                Add(Level.Bad, L.Say("Le disque " + item.Letter + " montre des signes de panne", "Drive " + item.Letter + " shows signs of failure"), L.Say("Copie tes fichiers importants ailleurs dès maintenant, puis remplace ce disque.", "Copy your important files elsewhere now, then replace this drive."));
            }
            if (f.Overheats == true)
            {
                Add(Level.Bad, L.Say("Ton PC ralentit à cause de la chaleur", "Heat slows your PC down"), (f.HottestCpu.HasValue ? L.Say("Processeur à " + f.HottestCpu.Value.ToString("0") + " °C. ", "Processor at " + f.HottestCpu.Value.ToString("0") + " °C. ") : "") + L.Say("Une limite de fréquence bien choisie supprime le ralentissement.", "A well-chosen frequency limit removes the slowdown."), Remedy.Heat);
            }
            else if (f.Overheats == false && f.HottestCpu >= 90.0)
            {
                Add(Level.Warning, L.Say("Ton processeur monte à ", "Your processor reaches ") + f.HottestCpu.Value.ToString("0") + " °C", L.Say("Il ne ralentit pas encore, mais il est proche de sa limite. Baisse un peu sa fréquence, ou limite les images par seconde de tes jeux.", "It does not slow down yet, but it is close to its limit. Lower its frequency a little, or limit the images per second of your games."), Remedy.Heat);
            }
            else if (f.Overheats == false)
            {
                string text = L.Say("Température", "Temperature");
                object obj;
                if (!f.HottestCpu.HasValue)
                {
                    obj = "";
                }
                else
                {
                    string[] obj2 = new string[5]
                    {
                        " (",
                        f.HottestCpu.Value.ToString("0"),
                        L.Say(" °C au plus", " °C at most"),
                        null,
                        null
                    };
                    object obj3;
                    if (!(f.CpuLimit > 0))
                    {
                        obj3 = "";
                    }
                    else
                    {
                        string text2 = L.Say(", avec la limite de ", ", with the limit of ");
                        uint? cpuLimit = f.CpuLimit;
                        obj3 = text2 + cpuLimit + " MHz";
                    }
                    obj2[3] = (string)obj3;
                    obj2[4] = ")";
                    obj = string.Concat(obj2);
                }
                Add(Level.Good, text + (string)obj, null);
            }
            else
            {
                Add(Level.Warning, L.Say("Température jamais mesurée", "Temperature never measured"), L.Say("Lance un benchmark : une à deux minutes suffisent pour savoir si la chaleur te freine.", "Run a benchmark: a minute or two shows whether heat holds you back."), Remedy.Benchmark);
            }
            DriveFacts driveFacts = f.Drives.FirstOrDefault((DriveFacts d) => d.Letter == f.SystemDrive);
            if (driveFacts != null && driveFacts.HardDisk == true)
            {
                Add(Level.Bad, L.Say("Windows est installé sur un disque dur", "Windows runs from a hard disk"), L.Say("C'est la première cause de lenteur. Un SSD changera tout, même sur un vieux PC.", "This is the main cause of a slow PC. An SSD changes everything, even on an old one."));
            }
            else if (driveFacts != null && driveFacts.HardDisk == false)
            {
                Add(Level.Good, L.Say("Windows sur SSD", "Windows on an SSD"), null);
            }
            if (driveFacts != null && driveFacts.TotalGb > 0.0)
            {
                if (driveFacts.FreeGb < 10.0 || driveFacts.FreeGb < 0.08 * driveFacts.TotalGb)
                {
                    Add(Level.Bad, L.Say("Le disque de Windows est presque plein", "The Windows drive is almost full"), L.Say("Il reste " + driveFacts.FreeGb.ToString("0") + " Go sur " + driveFacts.TotalGb.ToString("0") + ". Les mises à jour et le PC entier en souffrent.", driveFacts.FreeGb.ToString("0") + " GB left of " + driveFacts.TotalGb.ToString("0") + ". Updates and the whole PC suffer."), Remedy.Storage);
                }
                else
                {
                    Add(Level.Good, L.Say("Espace libre", "Free space"), null);
                }
            }
            List<GameFacts> list2 = f.Games.Where((GameFacts g) => f.Drives.Any((DriveFacts d) => d.Letter == g.Drive && d.HardDisk == true)).ToList();
            DriveFacts ssd;
            if (list2.Count > 0)
            {
                ssd = (from d in f.Drives
                    where d.HardDisk == false
                    orderby d.FreeGb descending
                    select d).FirstOrDefault();
                GameFacts gameFacts = (from g in list2.Where(Fits)
                    orderby g.SizeGb descending
                    select g).FirstOrDefault();
                string text3 = L.Say("Chargements lents, et parfois des images figées. ", "Slow loading, and sometimes frozen images. ");
                Add(detail: (ssd == null) ? (text3 + L.Say("Un SSD réglerait les deux.", "An SSD would solve both.")) : ((gameFacts != null) ? (text3 + L.Say(gameFacts.Name + " (" + gameFacts.SizeGb.Value.ToString("0") + " Go) tient sur ton SSD (" + ssd.Letter + "). Déplace-le depuis Steam, Epic ou Ubisoft Connect.", gameFacts.Name + " (" + gameFacts.SizeGb.Value.ToString("0") + " GB) fits on your SSD (" + ssd.Letter + "). Move it from Steam, Epic or Ubisoft Connect.")) : ((!list2.All((GameFacts g) => g.SizeGb.HasValue)) ? (text3 + L.Say("Vérifie s'il y a la place sur ton SSD " + ssd.Letter + " (" + ssd.FreeGb.ToString("0") + " Go libres).", "Check whether there is room on your SSD " + ssd.Letter + " (" + ssd.FreeGb.ToString("0") + " GB free).")) : (text3 + L.Say("Ton SSD " + ssd.Letter + " n'a pas assez de place (" + ssd.FreeGb.ToString("0") + " Go libres) : laisse comme ça, ou prends un SSD plus grand.", "Your SSD " + ssd.Letter + " lacks room (" + ssd.FreeGb.ToString("0") + " GB free): leave it so, or get a larger SSD.")))), level: Level.Warning, title: (list2.Count == 1) ? L.Say(list2[0].Name + " est sur un disque dur", list2[0].Name + " is on a hard disk") : L.Say(list2.Count + " jeux sont sur un disque dur", list2.Count + " games are on a hard disk"));
            }
            else if (f.Games.Count > 0)
            {
                Add(Level.Good, L.Say("Jeux sur SSD", "Games on an SSD"), null);
            }
            if (f.ScreenHz.HasValue && f.ScreenMaxHz > f.ScreenHz + 5)
            {
                int? screenHz = f.ScreenHz;
                string text4 = screenHz.ToString();
                screenHz = f.ScreenMaxHz;
                string french = "Ton écran tourne à " + text4 + " Hz au lieu de " + screenHz;
                screenHz = f.ScreenHz;
                string text5 = screenHz.ToString();
                screenHz = f.ScreenMaxHz;
                string title2 = L.Say(french, "Your screen runs at " + text5 + " Hz instead of " + screenHz);
                screenHz = f.ScreenMaxHz;
                string french2 = "Choisis " + screenHz + " Hz dans Affichage > Paramètres avancés. Tout devient plus fluide, gratuitement.";
                screenHz = f.ScreenMaxHz;
                Add(Level.Warning, title2, L.Say(french2, "Choose " + screenHz + " Hz in Display > Advanced settings. Everything gets smoother, for free."), Remedy.Display);
            }
            else if (f.ScreenHz.HasValue)
            {
                int? screenHz = f.ScreenHz;
                string french3 = "Écran à sa fréquence maximale (" + screenHz + " Hz)";
                screenHz = f.ScreenHz;
                Add(Level.Good, L.Say(french3, "Screen at its highest rate (" + screenHz + " Hz)"), null);
            }
            if (f.ScreenOnIntegrated != null)
            {
                Add(Level.Bad, L.Say("Ton écran est branché au mauvais endroit", "Your screen is plugged into the wrong place"), L.Say("Il passe par le processeur, pas par ta " + f.ScreenOnIntegrated + ". Branche le câble sur la carte graphique, plus bas à l'arrière du PC.", "It goes through the processor, not your " + f.ScreenOnIntegrated + ". Plug the cable into the graphics card, lower at the back of the PC."));
            }
            if (f.RamGb.HasValue)
            {
                if (f.RamGb < 7.5)
                {
                    Add(Level.Warning, L.Say("Seulement " + f.RamGb.Value.ToString("0") + " Go de mémoire", "Only " + f.RamGb.Value.ToString("0") + " GB of memory"), L.Say("16 Go rendent le PC bien plus à l'aise, et les jeux récents les demandent.", "16 GB makes the PC far more comfortable, and recent games ask for it."));
                }
                else if (f.FreeRamGb < 0.12 * f.RamGb)
                {
                    Add(Level.Warning, L.Say("La mémoire est presque pleine", "Memory is almost full"), L.Say("Il reste " + f.FreeRamGb.Value.ToString("0.0", L.T.Culture) + " Go. Ferme les programmes et les onglets que tu n'utilises pas.", f.FreeRamGb.Value.ToString("0.0", L.T.Culture) + " GB left. Close the programs and tabs you do not use."), Remedy.TaskManager);
                }
                else
                {
                    Add(Level.Good, L.Say("Mémoire", "Memory") + " (" + f.RamGb.Value.ToString("0") + L.Say(" Go)", " GB)"), null);
                }
            }
            if (f.RamModules == 1 && f.RamGb >= 7.5)
            {
                Add(Level.Warning, L.Say("Une seule barrette de mémoire", "A single memory module"), L.Say("Avec deux barrettes identiques, la mémoire va jusqu'à deux fois plus vite. Le gain se voit surtout en jeu.", "With two identical modules, memory is up to twice as fast. The gain shows mostly in games."));
            }
            if (f.RamMhz > 0.0 && f.RamRatedMhz > 1.1 * f.RamMhz)
            {
                string title3 = L.Say("Ta mémoire tourne en dessous de sa vitesse", "Your memory runs below its rated speed");
                double? ramMhz = f.RamMhz;
                string text6 = ramMhz.ToString();
                ramMhz = f.RamRatedMhz;
                string french4 = text6 + " au lieu de " + ramMhz + " MT/s. Sur un PC fixe, active le profil XMP ou EXPO dans le BIOS.";
                ramMhz = f.RamMhz;
                string text7 = ramMhz.ToString();
                ramMhz = f.RamRatedMhz;
                Add(Level.Warning, title3, L.Say(french4, text7 + " instead of " + ramMhz + " MT/s. On a desktop, turn on the XMP or EXPO profile in the BIOS."));
            }
            if (f.PowerSaver && !f.OnBattery)
            {
                Add(Level.Warning, L.Say("Windows est en mode économie d'énergie", "Windows is saving energy"), L.Say("PC branché, choisis « Meilleures performances » ou « Équilibré ».", "With the PC plugged in, choose “Best performance” or “Balanced”."), Remedy.PowerMode);
            }
            else if (!f.OnBattery)
            {
                Add(Level.Good, L.Say("Mode d'alimentation", "Power mode"), null);
            }
            if (f.IdleLoad >= 0.2)
            {
                Add(Level.Warning, L.Say("Un programme occupe ton processeur", "A program keeps your processor busy"), L.Say((100.0 * f.IdleLoad.Value).ToString("0") + " % utilisés sans rien faire" + ((f.BusiestProgram == null) ? "." : (", surtout par « " + f.BusiestProgram + " ».")), (100.0 * f.IdleLoad.Value).ToString("0") + " % in use while you do nothing" + ((f.BusiestProgram == null) ? "." : (", mostly by “" + f.BusiestProgram + "”."))), Remedy.TaskManager);
            }
            else if (f.IdleLoad.HasValue)
            {
                Add(Level.Good, L.Say("Processeur au calme", "Processor at rest"), null);
            }
            if (f.StartupPrograms > 8)
            {
                int? screenHz = f.StartupPrograms;
                string french5 = screenHz + " programmes se lancent avec Windows";
                screenHz = f.StartupPrograms;
                Add(Level.Warning, L.Say(french5, screenHz + " programs start with Windows"), L.Say("Désactive ceux dont tu n'as pas besoin tout le temps. Rien n'est désinstallé.", "Turn off the ones you do not always need. Nothing is uninstalled."), Remedy.Startup);
            }
            else if (f.StartupPrograms.HasValue)
            {
                Add(Level.Good, L.Say("Démarrage léger", "Light startup"), null);
            }
            if (f.DriverDate.HasValue && (today - f.DriverDate.Value).TotalDays > 400.0)
            {
                Add(Level.Warning, L.Say("Pilote graphique ancien", "Old graphics driver"), L.Say(f.GraphicsCard + " : pilote de " + f.DriverDate.Value.ToString("MMMM yyyy", L.T.Culture) + ". Un plus récent aide surtout les jeux sortis depuis.", f.GraphicsCard + ": driver from " + f.DriverDate.Value.ToString("MMMM yyyy", L.T.Culture) + ". A newer one mostly helps games released since."), Remedy.Driver);
            }
            else if (f.DriverDate.HasValue)
            {
                Add(Level.Good, L.Say("Pilote graphique", "Graphics driver"), null);
            }
            if (f.DaysSinceRestart > 14.0)
            {
                Add(Level.Warning, L.Say("Pas redémarré depuis " + f.DaysSinceRestart.Value.ToString("0") + " jours", "Not restarted for " + f.DaysSinceRestart.Value.ToString("0") + " days"), L.Say("Choisis « Redémarrer », pas « Arrêter » : avec le démarrage rapide, arrêter ne vide pas tout.", "Choose “Restart”, not “Shut down”: with fast startup, shutting down does not clear everything."), Remedy.Restart);
            }
            return list.OrderBy((Finding i) => i.Level).ToList();
            void Add(Level level, string title, string detail, Remedy remedy = Remedy.None)
            {
                list.Add(new Finding
                {
                    Level = level,
                    Title = title,
                    Detail = detail,
                    Remedy = remedy
                });
            }
            bool Fits(GameFacts g)
            {
                if (ssd != null)
                {
                    return g.SizeGb + Math.Max(15.0, 0.1 * ssd.TotalGb) <= ssd.FreeGb;
                }
                return false;
            }
        }

        public static string Verdict(IReadOnlyList<Finding> findings)
        {
            int num = findings.Count((Finding f) => f.Level == Level.Bad);
            int num2 = findings.Count((Finding f) => f.Level == Level.Warning);
            if (num + num2 == 0)
            {
                return L.Say("Tout va bien. Rien à changer sur ce PC.", "All good. Nothing to change on this PC.");
            }
            string title = findings[0].Title;
            if (num <= 0)
            {
                return L.Say((num2 == 1) ? ("1 amélioration possible : " + title) : (num2 + " améliorations possibles. La première : " + title), (num2 == 1) ? ("1 possible improvement: " + title) : (num2 + " possible improvements. First: " + title));
            }
            return L.Say((num == 1) ? ("1 problème important : " + title) : (num + " problèmes importants. Le premier : " + title), (num == 1) ? ("1 serious problem: " + title) : (num + " serious problems. First: " + title));
        }
    }
}
