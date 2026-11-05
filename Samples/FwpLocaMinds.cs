using fwp.localizator;
using UnityEngine;

namespace fwp.localizator.samples
{

    static public class FwpLocaMinds
    {
        static public bool IsReady => LocalizatorMinds.Languages != null;

        [RuntimeInitializeOnLoadMethod]
        static void init()
        {
            if (LocalizatorMinds.Languages == null) new FwpLanguages();
            if (LocalizatorMinds.Sheets == null) new SheetsMind();
        }

        static public void Presence() => init();
    }

}