using System.Collections.Generic;
using UnityEngine;
using System.IO;

namespace fwp.localizator.subtitles
{

	/// <summary>
	/// for structure see sample file
	/// search for file in Resources/localization/subtitles/
	/// 
	/// > load file
	/// > update(timecode) returns the line
	/// 
	/// ONLY WORKS WITH .txt files (using <TextAsset>)
	/// 
	/// </summary>
	public class LocalizationSubtitleFile
	{
		bool verbose = false;
		bool verbose_deep = false;

		/// <summary>
		/// Text Assets are a format for imported text files. When you drop a text file into your Project Folder, 
		/// it will be converted to a Text Asset. The supported text formats are:
		/// </summary>
		// readonly string[] supportedExtensions = new[] { "txt","html", "htm","xml","bytes","json","csv","yaml","fnt", };

		const string locaSubPath = "localization/subtitles/";
		const string regLineEnding = "\r\n|\r|\n";
		TextAsset ta;

		List<LocalizationSubtitleLine> lines = new List<LocalizationSubtitleLine>();

		string _path;

		int lastLineIndex = -1; // -1 : none
		string lastLineValue;

		/// <summary>
		/// was setup and HAS LINES
		/// </summary>
		public bool IsValid
		{
			get
			{
				if (ta == null) return false;
				// if (string.IsNullOrEmpty(_path)) return false;
				if (lines == null) return false;
				return lines.Count > 0;
			}
		}

		/// <summary>
		/// activate some logs
		/// </summary>
		public bool FlagVerbose() => verbose = true;
		public bool FlagVerboseDeep() => verbose_deep = true;

		public LocalizationSubtitleFile(string videoFileName, bool setVerbose = false)
		{
			if (setVerbose) FlagVerbose();

			if (!string.IsNullOrEmpty(videoFileName))
			{
				setupForVideo(videoFileName);
			}
		}

		/// <summary>
		/// solve all data based on video file name
		/// seek subtitle file within resources path
		/// </summary>
		public LocalizationSubtitleFile setupForVideo(string videoFileName)
		{
			_path = Path.Combine(locaSubPath, videoFileName);
			ta = Resources.Load<TextAsset>(_path);

			//https://docs.unity3d.com/Manual/class-TextAsset.html
			if (ta == null)
			{
				if (verbose)
				{
					Debug.LogWarning("<color=red>failed to load</color> TextAsset @ " + _path);
					Debug.LogWarning("> file does not exist ? or must be .txt");
				}

				_path = null; // invalid

				return null;
			}

			// NOTE: DO NOT REMOVE EMPTY LINES (separator)

			//https://stackoverflow.com/questions/1508203/best-way-to-split-string-into-lines
			string[] rawLines = System.Text.RegularExpressions.Regex.Split(ta.text, regLineEnding);

			if (rawLines.Length <= 0) Debug.LogWarning("no lines from raw text");
			else
			{
				if (verbose) log("solving sub(s) out of x" + rawLines.Length + " lines");

				lines = new List<LocalizationSubtitleLine>();
				lastLineIndex = -1;

				List<string> tmp = new();

				int cntEmptyLines = 0;

				// has gathered enough content along the loop ? creating sub with it
				// need 3x elements : number|timing|phrase
				void flush()
				{
					if (tmp.Count > 2)
					{
						lines.Add(new LocalizationSubtitleLine(tmp));
						if (verbose) Debug.Log("+entry | size x" + tmp.Count);
					}
					tmp.Clear();
				}

				//tmp will gather data until an empty line is reached
				for (int i = 0; i < rawLines.Length; i++)
				{
					// remove line endings
					string line = rawLines[i].TrimEnd();

					if (verbose_deep) Debug.Log($"  #{i} (" + line.Length + ") --> " + line);

					// this line has content, keep it
					if (line.Length > 0)
					{
						tmp.Add(line);
						if (verbose) Debug.Log(" >> " + line);
					}
					else // empty line
					{
						cntEmptyLines++;
						flush();
					}
				}

				// last sub might not be followed by an empty line
				flush();

				if (cntEmptyLines <= 0)
				{
					Debug.LogWarning("entries for subtitles MUST HAVE empty line in between each");
				}
			}

#if UNITY_EDITOR
			log("<b>loaded subtitles</b> for video : " + videoFileName + " | at path : " + _path + " | lines count : " + lines.Count);
			if (lines.Count > 0) log("<b>loaded subtitles</b>  L first line : " + lines[0].buffLine);
			else log("no subtitles will be displayed ...");
#endif

			//for (int i = 0; i < lines.Count; i++) Debug.Log("  " + lines[i].line);

			return this;
		}

		/// <summary>
		/// give timecode => return new line if any new found
		/// keep track of last line of last timecode
		/// </summary>
		public string extractLastLine(double timecode)
		{
			if(IsValid)
			{
				int idx = getLineIndexByTimecode(timecode);
				if(idx != lastLineIndex)
				{
					lastLineIndex = idx;

					if(lastLineIndex > -1)
					{
						lastLineValue = lines[lastLineIndex].buffLine;
						return lastLineValue;
					}
				}
			}

			// no change
			return null;
		}

		/// <summary>
		/// give a timecode => return subtitle line
		/// </summary>
		public string extractLine(double timecode)
		{
			// can't update invalid subtitle
			if (IsValid)
			{
				int idx = getLineIndexByTimecode(timecode);
				if(idx > -1)
				{
					string line = lines[idx].buffLine;
					if(line != null)
					{
						if (verbose_deep) log($"time?{timecode} > text:{line}");
						return line;
					}
				}
				
			}

			if (verbose_deep) log($"timecode is oob");

			return string.Empty;
		}

		int getLineIndexByTimecode(double timecode)
		{
			for (int i = 0; i < lines.Count; i++)
			{
				if (lines[i].isWithingLineTimecodeRange(timecode))
				{
					return i;
				}
			}
			return -1;
		}

		public string stringify()
		{
			string ret = " ↓↓↓ ";

			if (!IsValid)
			{
				ret += "	INVALID";
				return ret;
			}

			ret += _path + " x" + lines.Count;
			foreach (var l in lines)
			{
				ret += "\n> " + l.stringify();
			}
			return ret;
		}

		static public void log(string msg, object tar = null)
		{
			Debug.Log("[subtitles] " + msg, tar as Object);
		}
	}

	/// <summary>
	/// 
	/// #0 >	1
	/// #1 >	00:01:26,880 --> 00:01:32,160
	/// #2 >	a subtitle sentence.
	/// 
	/// </summary>
	public class LocalizationSubtitleLine
	{
		//int id = -1;
		float timecode_start = 0f;
		float timecode_end = 0f;

		public string rawLine = string.Empty; // actual value stored in file
		public string buffLine = string.Empty; // translated content from rawLine id

		public LocalizationSubtitleLine(List<string> rawLines)
		{
			//id = int.Parse(rawLines[0]);

			//Debug.Log("  generated subtitle line #" + id);

			string timecode = rawLines[1];
			string[] tmp;
			string[] fields;

			//for (int i = 0; i < rawLines.Count; i++) Debug.Log(rawLines[i]);

			//start
			tmp = timecode.Split(' '); // HH:MM:SS,MMM
			fields = tmp[0].Split(':');
			timecode_start = int.Parse(fields[0]) * 60f * 60f; // HH
			timecode_start += int.Parse(fields[1]) * 60f; // MM
			fields = fields[2].Split(',');
			timecode_start += int.Parse(fields[0]); // SS
			timecode_start += int.Parse(fields[1]) / 1000f; // MMM -> SS

			//Debug.Log(timecode + " --> " + timecode_start);

			//end
			fields = tmp[tmp.Length - 1].Split(':');
			timecode_end = int.Parse(fields[0]) * 60f * 60f; // HH
			timecode_end += int.Parse(fields[1]) * 60f; // MM
			fields = fields[2].Split(',');
			timecode_end += int.Parse(fields[0]); // SS
			timecode_end += int.Parse(fields[1]) / 1000f; // MMM -> SS

			//Debug.Log(timecode + " --> " + timecode_end);

			// actual subtitle line(s) (after timings), each one is localized
			for (int i = 2; i < rawLines.Count; i++)
			{
				if (i > 2)
				{
					rawLine += "\n";
					buffLine += "\n";
				}
				rawLine += rawLines[i];
				buffLine += localizeLine(rawLines[i]);
			}
		}

		public string stringify()
		{
			return "line #" + rawLine + " [" + timecode_start + " , " + timecode_end + "] : " + buffLine;
		}

		/// <summary>
		/// specific way to localize line loca UID
		/// </summary>
		virtual protected string localizeLine(string line)
		{
			return LocalizationQuery.GetContent(line);
		}

		public bool isWithingLineTimecodeRange(double timecode, bool verbose = false)
		{
			if (timecode < timecode_start)
			{
				if (verbose) Debug.Log($"timecode {timecode} < start {timecode_start}");
				return false;
			}

			if (timecode > timecode_end)
			{
				if (verbose) Debug.Log($"timecode {timecode} > end {timecode_end}");
				return false;
			}

			if (verbose) Debug.Log($"timecode {timecode} match ! {rawLine}");

			return true;
		}

	}
}