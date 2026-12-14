using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Collections.Generic;
using System.Text;
using System.Windows;
using System.Windows.Markup;
using System.Xml.Linq;

namespace GPOCasebook
{
    internal static class L
    {
        public static readonly string[] Names = { "English", "فارسی", "Türkçe", "Русский", "العربية" };
        public static int Index;
        public static bool Light;
        public static FlowDirection Direction { get { return Index == 1 || Index == 4 ? FlowDirection.RightToLeft : FlowDirection.LeftToRight; } }
        private static readonly Dictionary<string,string[]> Library = Read();
        private static Dictionary<string,string[]> Read()
        {
            var result = new Dictionary<string,string[]>();
            using (var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("Languages.txt"))
            using (var reader = new StreamReader(stream))
            {
                string line;
                while ((line = reader.ReadLine()) != null)
                {
                    if (String.IsNullOrWhiteSpace(line)) continue;
                    var words = line.Split('|');
                    if (words.Length != 5) throw new InvalidDataException("Translation row " + words[0]);
                    result.Add(words[0], words);
                }
            }
            return result;
        }
        public static string T(string key)
        {
            string[] words;
            return key != null && Index > 0 && Library.TryGetValue(key, out words) ? words[Index] : key;
        }

        public static void Load(string root)
        {
            try
            {
                var path = Path.Combine(root,"display.txt");
                if (!File.Exists(path) || new FileInfo(path).Length > 20) return;
                int value;
                if (Int32.TryParse(File.ReadAllText(path), out value) && value >= 0 && value < 10)
                { Index = value % 5; Light = value >= 5; }
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) { }
        }
        public static void Save(string root)
        {
            try
            {
                Directory.CreateDirectory(root);
                Archive.WriteFile(Path.Combine(root,"display.txt"), true, s => s.WriteByte((byte)('0' + Index + (Light ? 5 : 0))));
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            { MessageBox.Show(ex.Message, "AFRF GPOCasebook"); }
        }

        private static readonly Dictionary<string,string> Day = new Dictionary<string,string> {
            {"#0C121C","#EFF4F8"}, {"#0C1520","#FFFFFF"}, {"#0D2730","#FFFFFF"},
            {"#101A28","#F9FCFF"}, {"#121D2B","#FFFFFF"}, {"#142131","#F2F7FC"},
            {"#162334","#FFFFFF"}, {"#172638","#FFFFFF"}, {"#1A293A","#E4EEF5"},
            {"#1C2C41","#FFFFFF"}, {"#203349","#E4F6F4"}, {"#244156","#CDECE9"},
            {"#24445A","#056E68"}, {"#25374A","#D9EBF4"}, {"#263C50","#D9E7F5"},
            {"#27384C","#CCDCE7"}, {"#31536A","#11685F"}, {"#334B64","#BDCFDE"},
            {"#3A506B","#B8CDD9"}, {"#3A516B","#B8CDD9"}, {"#7ADACD","#007267"},
            {"#9DB0C6","#4B6477"}, {"#B8CDE1","#42586F"}, {"#E9EFF8","#122A3B"},
            {"#FFD389","#975100"}, {"#FFAAA2","#B32930"}
        };
        public static string Color(string value)
        {
            string color;
            return Light && Day.TryGetValue(value, out color) ? color : value;
        }
        public static Window WindowFrom(Stream stream)
        {
            var doc = XDocument.Load(stream);
            foreach (var a in doc.Descendants().Attributes())
            {
                switch (a.Name.LocalName)
                {
                    case "Text": case "Header": case "Content": case "ToolTip": case "AutomationProperties.Name":
                        a.Value = T(a.Value); break;
                    case "Value": case "Background": case "Foreground": case "BorderBrush": case "Color": case "Fill":
                        a.Value = Color(a.Value); break;
                }
            }
            using (var reader = doc.CreateReader())
            {
                var w = (Window)XamlReader.Load(reader);
                w.FlowDirection = Direction;
                w.FontFamily = new System.Windows.Media.FontFamily("Segoe UI Variable Text, Segoe UI, Tahoma");
                w.Width = Math.Min(w.Width,SystemParameters.WorkArea.Width);
                w.Height = Math.Min(w.Height,SystemParameters.WorkArea.Height);
                return w;
            }
        }
    }
}
