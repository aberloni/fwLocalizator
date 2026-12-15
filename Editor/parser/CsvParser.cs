using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace fwp.localizator.editor
{
	using System.IO;
	using System.Text;

	/// <summary>
	/// must fill with leading numbers
	/// </summary>
	public enum SheetParseType
	{
		none = 0,
		autofill, // add 01,02,03 if UID doesn't change
	}

	[System.Serializable]
	public class CsvParser
	{
		static public bool Verbose => LocalizationMind.Verbose;

		/// <summary>
		/// increment when the content of cells changes format
		/// 1 : cells are unescaped (no surrounding quotes, real line breaks)
		/// </summary>
		const int FORMAT_VERSION = 1;

		/// <summary>
		/// 0 when loaded from a .parser file older than this field
		/// </summary>
		[System.Runtime.Serialization.OptionalField]
		int version = FORMAT_VERSION;

		/// <summary>
		/// parent tab
		/// assigned during generation
		/// </summary>
		public DataSheetTab tab;

		/// <summary>
		/// [tabName]_[ssheetGUID]
		/// </summary>
		public string ParserFileName => tab.TxtFileName;

		//public DataSheetTab Tab => LocalizatorUtilsEditor.tab_fetch(tabUid);

		/// <summary>
		/// contains header of column
		/// to find column of each lang
		/// </summary>
		public CsvLineRaw Header => lines[0];

		/// <summary>
		/// mirror of txt CSV cell repartition but include some text treatment
		/// </summary>
		public List<CsvLineRaw> lines = new();

		/// <summary>
		/// sorted by languages
		/// </summary>
		public List<CsvLineLang> localizes = new();

		public override string ToString() => tab.tabName + ":" + ParserFileName;

		public void logRaw()
		{
			Debug.Log("parser.raw	<b>" + tab.DisplayName + "</b>	lines x" + lines.Count);

			for (int i = 0; i < lines.Count; i++)
			{
				var line = lines[i];
				Debug.Log("	#" + i + " cells x" + line.cells.Count);
				foreach (var c in line.cells) Debug.Log("		> " + c);
			}
		}

		public void logLocalized(IsoLanguages iso)
		{
			Debug.Log("parser.loca	<b>" + tab.DisplayName + "</b>	iso:" + iso + " x" + localizes.Count);
			foreach (var l in localizes)
			{
				if (!l.hasLocalization(iso)) Debug.Log(l.key + "=<color=red>[missing " + iso + "]</color>");
				else Debug.Log(l.key + "	= " + l.localized[(int)iso]);
			}
		}

		public void logMissing(IsoLanguages iso)
		{
			Debug.Log("parser.loca.missing	<b>" + tab.DisplayName + "</b>	iso:" + iso + " x" + localizes.Count);
			foreach (var l in localizes)
			{
				if (!l.hasLocalization(iso)) Debug.Log(l.key + "=<color=red>[missing " + iso + "]</color>");
			}
		}

		public int getLangColumnIndex(IsoLanguages lang, bool warning = false)
		{
			if (lines.Count <= 0)
			{
				Debug.LogError("no lines in csv ?");
				return -1;
			}

			// after CSV treatment on import, header is removed,
			// language are on first line
			string[] langs = Header.cells.ToArray(); // each lang of cur line
			if (langs.Length <= 0)
			{
				Debug.LogError("no cells for lang line ?");
				return -1;
			}

			string langStr = lang.ToString().ToLower();
			// Debug.Log("solving : " + langStr);

			for (int j = 0; j < langs.Length; j++)
			{
				string cellLang = langs[j].Trim().ToLower();

				// cell content is too small for lang
				if (cellLang.Length < 2)
				{
					// Debug.LogWarning("cell value is too small for language ?");
					continue; // empty~
				}

				// Debug.Log("#" + j + " ? cell:" + cellLang + " vs " + langStr);

				// is the right language ?
				if (cellLang == langStr)
				{
					// Debug.Log(" ! found lang " + lang + " at column #" + j);
					return j;
				}
			}

			if (warning)
			{
				Debug.LogWarning("sheet import : <b>no column</b> for lang : <b>" + lang + "</b> | out of langs x" + langs.Length);
			}

			return -1;
		}

		public CsvParser(DataSheetTab tab, string path)
		{
			if (string.IsNullOrEmpty(path))
			{
				Debug.LogError("path is null:empty ? for tab:" + tab.DisplayName);
				return;
			}

			generateFromPath(tab, path);
		}

		public void save() => CsvSerializer.save(this,
			LocalizationPaths.sysImports + ParserFileName + CsvSerializer.parserExtDot);

		void generateFromPath(DataSheetTab tab, string path)
		{
			Debug.Assert(!string.IsNullOrEmpty(path), "path is empty/null ?");

			string raw = File.ReadAllText(path);

			this.tab = tab;

			List<CsvLineRaw> rows = readRows(raw);

			int uidColumn = (int)tab.tabParams.uidColumn;

			// UID of a skipped line (no localization), given to the next line if it has none
			string pendingUid = string.Empty;

			// line just under header of langs
			int firstContentLine = tab.tabParams.langLineIndex;
			for (int i = firstContentLine; i < rows.Count; i++)
			{
				CsvLineRaw line = rows[i];

				// check if matching value
				if (line.hasAnyLocalization(uidColumn))
				{
					if (tab.parseType == SheetParseType.autofill
						&& pendingUid.Length > 0
						&& string.IsNullOrWhiteSpace(line.cells[uidColumn]))
					{
						line.cells[uidColumn] = pendingUid;
					}

					pendingUid = string.Empty;
					lines.Add(line);
				}
				else if (uidColumn < line.cells.Count && !string.IsNullOrWhiteSpace(line.cells[uidColumn]))
				{
					pendingUid = line.cells[uidColumn].Trim();
				}
			}

			if (LocalizationMind.Verbose)
			{
				Debug.Log("lines x" + lines.Count);
				foreach (var l in lines) Debug.Log("> " + l.raw);
			}

		}

		public void generateLocalization()
		{
			Debug.Log("CSV <b>filling localizations</b> from extracted lines x" + lines.Count);

			int _col = (int)tab.tabParams.uidColumn;

			bool foundAny = false;

			// from every possible languages
			// search column index
			Dictionary<string, int> langColumns = new();
			var langs = System.Enum.GetValues(typeof(IsoLanguages));
			for (int i = 0; i < langs.Length; i++)
			{
				IsoLanguages iso = (IsoLanguages)i;

				int index = getLangColumnIndex(iso);

				foundAny |= index >= 0;

				// search lang col if current iso
				langColumns.Add(iso.ToString(), index);
			}

			if (!foundAny)
			{
				Debug.LogError("could not extract any language column ?");
				Debug.LogError("double check lang row index");
				return;
			}

			if (langColumns.Count <= 0)
			{
				Debug.LogWarning("empty langs columns ?");
				return;
			}

			// within same document
			List<string> duplicates = new();

			foreach (var line in lines)
			{
				Debug.Assert(line != null);
				string key = line.cells[_col].Trim();

				// header must always be localizes[0], it is skipped on export
				if (line == Header && key.Length <= 0) key = "uid";

				if (string.IsNullOrEmpty(key))
				{
					Debug.LogWarning($"{tab.tabName} :	a key is null");
					Debug.LogWarning("line is : " + line.raw);
					continue;
				}

				if (duplicates.Contains(key))
				{
					Debug.LogError("<color=red>already contains</color> : <b>" + key + "</b> tab:" + tab.tabName);
				}

				if (line != Header) duplicates.Add(key);

				CsvLineLang csvLang = new(key);
				for (int i = 0; i < langs.Length; i++)
				{
					IsoLanguages iso = (IsoLanguages)i;

					// search lang col if current iso
					int langCol = langColumns[iso.ToString()];

					// iso not present in line
					if (langCol < 0) continue;

					if (langCol >= line.cells.Count)
					{
						Debug.LogWarning(ParserFileName + " line doesn't have enought cells (x" + line.cells.Count + ") for iso:" + iso + " (column:" + langCol + ")");
						Debug.LogWarning(ParserFileName + " raw:" + line);
						continue;
					}

					csvLang.addLang((IsoLanguages)i, line.cells[langCol]);
				}

				localizes.Add(csvLang);
			}

		}

		/// <summary>
		/// append 01,02,03 to keys
		/// </summary>
		public void fillAutoUid(int uidColumn, bool verbose = false)
		{
			Debug.Log("		autofill lines x" + lines.Count);
			string _activeUid = string.Empty;
			int cnt = 0;

			// search for first valid UID line
			/*
			int startIndex = 1;
			while (_activeUid.Length <= 0)
			{
				var lineFields = lines[startIndex].cells;
				if (lineFields.Count < 2) continue;
				var uid = lineFields[uidColumn].Trim();
				if (!string.IsNullOrEmpty(uid)) _activeUid = uid;
				else startIndex++;
			}
			*/

			//first line is languages header
			for (int j = 0; j < lines.Count; j++)
			{
				Debug.Assert(!isEmptyLine(j), "autofill an empty line ?");

				var key = lines[j].cells[uidColumn].Trim(); // uid key

				//Debug.Log("#" + j + "	=> <b>" + key + "</b> (active:" + _activeUid + ")");

				if (string.IsNullOrEmpty(key))
				{
					key = _activeUid;
				}
				else if (key != _activeUid)
				{
					_activeUid = key;
					cnt = 0;
				}

				key = _activeUid;
				cnt++; // UID index starts at 01

				if (cnt < 10) key = key + "-0" + cnt;
				else key = key + "-" + cnt;

				Debug.Assert(!string.IsNullOrEmpty(key), "no key to inject ?");

				lines[j].cells[uidColumn] = key;

				if (verbose) Debug.Log("  <b>autofilled</b> key : " + key);
			}

		}

		bool isEmptyLine(int lineIndex)
		{
			var lineFields = lines[lineIndex].cells;
			return lineFields.Count < 2;
		}

		/// <summary>
		/// empty UID but has values
		/// </summary>
		bool isLinePartOfABlock(int lineIndex, int column)
		{
			var line = lines[lineIndex];

			// empty line is end of block
			if (line.cells.Count < 2) return false;

			// https://learn.microsoft.com/en-us/dotnet/api/system.string.trim?view=net-9.0
			// Removes all leading and trailing white-space characters from the current string.
			var _uid = line.cells[column].Trim();

			// I have values but not UID => use UID of line above
			return string.IsNullOrEmpty(_uid);
		}

		bool isPartOfBlock(int lineIndex, string blockUid, int column)
		{
			var line = lines[lineIndex];

			// empty line is end of block
			if (line.cells.Count < 2) return false;

			// https://learn.microsoft.com/en-us/dotnet/api/system.string.trim?view=net-9.0
			// Removes all leading and trailing white-space characters from the current string.
			var _uid = line.cells[column].Trim();

			// I have values but not UID => use UID of line above
			if (string.IsNullOrEmpty(_uid)) return true;

			return _uid == blockUid;
		}

		/// <summary>
		/// check if next line is part of the same dialog
		/// either uid of next line is the same
		/// or empty uid field BUT as values in the line => not an empty line
		/// empty line = end of block
		/// </summary>
		bool isNextLinePartOfBlock(string currentLineUid, int uidColumn, int nextLineIndex)
		{
			if (nextLineIndex >= lines.Count)
				return false;

			var line = lines[nextLineIndex];

			// empty line is end of block
			if (line.cells.Count < 2) return false;

			// https://learn.microsoft.com/en-us/dotnet/api/system.string.trim?view=net-9.0
			// Removes all leading and trailing white-space characters from the current string.
			var _uid = line.cells[uidColumn].Trim();

			// has UID ? is it the same ?
			if (!string.IsNullOrEmpty(_uid))
			{
				//Debug.Log(_uid + " vs " + currentLineUid);
				return _uid == currentLineUid.Trim();
			}

			// auto fill
			return true;
		}

		/// <summary>
		/// split raw CSV into rows of unescaped cells
		/// - a cell can be wrapped in quotes, it can then contain , and line breaks
		/// - "" within a wrapped cell is a literal "
		/// - empty cells are kept to keep column index coherent
		/// - empty lines are ignored
		/// - line breaks within a cell are normalized to \n
		/// </summary>
		static List<CsvLineRaw> readRows(string raw)
		{
			const char quote = ParserStatics.SPREAD_CELL_ESCAPE_VALUE;

			List<CsvLineRaw> rows = new();
			List<string> cells = new();
			StringBuilder sb = new();

			bool inQuotes = false;
			bool cellStart = true;
			int rowStart = 0;

			// i == Length : flush last row
			for (int i = 0; i <= raw.Length; i++)
			{
				bool end = i >= raw.Length;
				char cur = end ? '\n' : raw[i];

				if (inQuotes && !end)
				{
					if (cur == quote)
					{
						if (i + 1 < raw.Length && raw[i + 1] == quote)
						{
							sb.Append(quote);
							i++;
						}
						else inQuotes = false;
					}
					else if (cur == '\r')
					{
						sb.Append('\n');
						if (i + 1 < raw.Length && raw[i + 1] == '\n') i++;
					}
					else sb.Append(cur);

					continue;
				}

				if (cur == quote && cellStart)
				{
					inQuotes = true;
					cellStart = false;
				}
				else if (cur == ParserStatics.SPREAD_CELL_SEPARATOR)
				{
					cells.Add(sb.ToString());
					sb.Clear();
					cellStart = true;
				}
				else if (cur == '\n' || cur == '\r')
				{
					// \r\n : second char gives an empty line, ignored
					if (i > rowStart)
					{
						cells.Add(sb.ToString());

						CsvLineRaw row = new(raw.Substring(rowStart, i - rowStart));
						row.cells.AddRange(cells);
						rows.Add(row);
					}

					cells.Clear();
					sb.Clear();
					cellStart = true;
					rowStart = i + 1;
				}
				else
				{
					sb.Append(cur);
					cellStart = false;
				}
			}

			if (inQuotes) Debug.LogWarning("CSV : a quoted cell is never closed");

			return rows;
		}

		public string getCleanedCsvText()
		{
			StringBuilder sb = new StringBuilder();

			for (int i = 0; i < lines.Count; i++)
			{
				sb.AppendLine(lines[i].stringify());
			}

			return sb.ToString();
		}

		public string[] extractKeys()
		{
			List<string> keys = new();
			for (int i = 1; i < localizes.Count; i++)
			{
				keys.Add(localizes[i].key);
			}
			return keys.ToArray();
		}

		/// <summary>
		/// key=value
		/// key=value
		/// ....
		/// </summary>
		public string dumpLangFileContents(IsoLanguages lang)
		{
			StringBuilder output = new StringBuilder();

			// first is header
			for (int i = 1; i < localizes.Count; i++)
			{
				var line = localizes[i];
				bool has = line.hasLocalization(lang);

				if (has)
				{
					string val = line.localized[(int)lang];
					val = sanitizeValue(val);
					output.AppendLine(line.key + "=" + val);
				}
			}

			return output.ToString();
		}

		/// <summary>
		/// trim spaces (but keep line breaks) and make it fit on a single line
		/// </summary>
		static string sanitizeValue(string val)
		{
			int start = 0;
			int end = val.Length;
			while (start < end && isBlank(val[start])) start++;
			while (end > start && isBlank(val[end - 1])) end--;

			return ParserStatics.EncodeValue(val.Substring(start, end - start));
		}

		static bool isBlank(char c) => c != '\n' && char.IsWhiteSpace(c);

		static CsvParser[] _parsers;

		static public void refreshCache()
		{
			//Debug.Log("refresh CSV cache");

			string[] csvPaths = Directory.GetFiles(
				LocalizationPaths.sysImports, "*." + CsvSerializer.parserExt);

			if (csvPaths.Length <= 0)
			{
				Debug.LogWarning("no csvs found @ " + LocalizationPaths.sysImports);
				return;
			}

			List<CsvParser> output = new List<CsvParser>();
			for (int i = 0; i < csvPaths.Length; i++)
			{
				var csv = CsvSerializer.load(csvPaths[i]);
				if (csv == null)
				{
					Debug.LogError("unreadable parser, tab is ignored : " + csvPaths[i]);
					continue;
				}

				// saved by an older version : parse again from local txt
				if (csv.version != FORMAT_VERSION)
				{
					var updated = GenerateSheetUtils.csv_parse(csv.tab);
					if (updated != null) csv = updated;
					else Debug.LogWarning("outdated parser, tab must be imported again : " + csvPaths[i]);
				}

				output.Add(csv);
			}

			_parsers = output.ToArray();
		}

		static public CsvParser[] loadParsers()
		{
			if (_parsers == null) refreshCache();
			return _parsers;
		}

		static public CsvParser getParser(DataSheetTab tab)
		{
			var ps = loadParsers();

			List<CsvParser> ret = new();

			foreach (var parser in ps)
			{
				if (parser.tab.compare(tab))
				{
					ret.Add(parser);
				}
			}

			if (ret.Count > 1)
			{
				Debug.LogWarning("found multiple instance of tab" + tab.tabUrlId);
				return null;
			}

			if (ret.Count <= 0)
			{
				Debug.LogWarning("missing parser : " + tab.tabUrlId);
				return null;
			}

			return ret[0];
		}

		static public string getCellValue(string lineUid, int cell)
		{
			var csvs = CsvParser.loadParsers();

			foreach (var csv in csvs)
			{
				// search for line
				foreach (var l in csv.lines)
				{
					// search for cell with uid
					foreach (var val in l.cells)
					{
						if (val.Contains(lineUid))
						{
							LocalizationMind.log("found " + lineUid + " cell in CSV:" + csv.tab.DisplayName + " => returning column #" + cell);

							return l.cells[cell];
						}
					}
				}
			}

			LocalizationMind.logw("could not find a cell value for uid : " + lineUid);

			return string.Empty;
		}

	}

}
