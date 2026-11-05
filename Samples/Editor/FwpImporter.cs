using fwp.localizator.editor;
using UnityEngine;

namespace fwp.localizator.samples.editor
{
    public class FwpImporter : WinEdImporter
    {
        [UnityEditor.MenuItem("Window/Localizator/Samples/(win)Importer", false, 1)]
        static void init() => GetWindow<FwpImporter>();


        protected override void ReplaceMinds()
        {
            base.ReplaceMinds();

            FwpLocaMinds.Presence();
        }
    }
}