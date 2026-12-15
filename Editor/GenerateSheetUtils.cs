using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// all tools to clean and generate stuff
/// from imported content
/// </summary>
namespace fwp.localizator.editor
{
	using fwp.localizator;
	using UnityEditor;
	using System.IO;
	using System.Text;

	public class GenerateSheetUtils
	{
		static public string raw_file_locate(DataSheetTab tab)
		{
			// [path]/tab_uid.txt
			string path = Path.Combine(
				LocalizationPaths.sysImports, tab.TxtFileName + LocalizationPaths.langExtDot);

			if (File.Exists(path)) return path;

			Debug.LogWarning("no tab txt @ " + path);
			return null;
		}

		/// <summary>
		/// parse tab and save result
		/// on failure : keeps the parser file already there (if any)
		/// </summary>
		static public void csv_file_generate(DataSheetTab tab)
		{
			var csv = csv_parse(tab);

			if (csv == null)
			{
				Debug.LogError("CSV parsing failed, nothing saved for tab : " + tab.DisplayName);
				return;
			}

			csv.save();
		}

		/// <summary>
		/// parse tab from local txt, without saving
		/// null : no txt or nothing to extract from it
		/// </summary>
		static public CsvParser csv_parse(DataSheetTab tab)
		{
			string path = raw_file_locate(tab);
			if (path == null) return null;

			Debug.Log("CSV <b>parsing</b> (" + tab.tabUrlId + "|" + tab.parseType + ") : " + path);

			// read and create csv
			var csv = new CsvParser(tab, path);

			if (tab.parseType == SheetParseType.autofill)
			{
				// solve all UIDs inc numbering
				csv.fillAutoUid((int)tab.tabParams.uidColumn);
			}

			// fill localizations
			csv.generateLocalization();

			return csv.localizes.Count > 0 ? csv : null;
		}

		static public void csv_generate(LocaDataSheet sheet)
		{
			foreach (var tab in sheet.tabs)
			{
				csv_file_generate(tab);
			}
		}
		static public void csvs_generate(LocaDataSheet[] sheets)
		{
			foreach (var sheet in sheets)
			{
				csv_generate(sheet);
			}
		}

		static public void trads_generate()
		{
			var sups = LocalizatorMinds.Languages.getSupportedLanguages();

			Debug.Log("<b>generating exports</b> for x" + sups.Length + " languages");

			EditorUtility.DisplayProgressBar("converting loca", "loading...", 0f);

			// sanity_duplicates();

			for (int i = 0; i < sups.Length; i++)
			{
				IsoLanguages lang = sups[i];

				EditorUtility.DisplayProgressBar(
					"converting loca", "langage : " + lang.ToString(), (1f * i) / (1f * sups.Length));

				// LocalizationMind.log("generating for x" + sups.Length + " languages");
				trad_file_generate(lang);
			}

			EditorUtility.ClearProgressBar();

			AssetDatabase.Refresh();
		}

		/// <summary>
		/// merge all tabs into a single file for given language
		/// </summary>
		static public void trad_file_generate(IsoLanguages lang)
		{
			var parsers = CsvParser.loadParsers();

			if (parsers == null || parsers.Length <= 0)
			{
				Debug.LogError("no parsers, lang file not generated : " + lang);
				return;
			}

			StringBuilder output = new();

			LocalizationMind.log("<color=white>file : <b>" + lang.ToString().ToUpper() + "</b></color> | parsers x" + parsers.Length);

			foreach (var csv in parsers)
			{
				string content = csv.dumpLangFileContents(lang);
				LocalizationMind.log("	+csv	" + csv.ParserFileName + "	(" + lang + ")	len:" + content.Length);

				output.AppendLine(content);
			}

			//save

			if (!Directory.Exists(LocalizationPaths.sysLangs))
			{
				LocalizationMind.log("create missing directory : " + LocalizationPaths.sysLangs);
				Directory.CreateDirectory(LocalizationPaths.sysLangs);
			}

			string outputPath = Path.Combine(
				LocalizationPaths.sysLangs,
				"lang_" + lang + LocalizationPaths.langExtDot);

			LocalizationMind.log("saving : " + outputPath + " (" + output.Length + " char)");

			// https://learn.microsoft.com/en-us/dotnet/api/system.io.file.writealltext?view=net-9.0
			File.WriteAllText(outputPath, output.ToString());
		}

		static public void sanity_duplicates()
		{
			var parsers = CsvParser.loadParsers();
			Dictionary<string, string> uKeys = new();

			foreach (var csv in parsers)
			{
				string[] keys = csv.extractKeys();
				foreach (var k in keys)
				{
					if (uKeys.ContainsKey(k))
					{
						Debug.LogError("<color=red>duplicate key</color> <b>" + k + "</b> @ " + csv + " | first found in: " + uKeys[k]);
					}
					else
					{
						uKeys.Add(k, csv.ToString());
					}
				}
			}

		}

	}
}