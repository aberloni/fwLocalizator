using fwp.localizator;
using UnityEngine;

namespace fwp.localizator.samples
{
    public class FwpLanguages : LanguagesMind
    {

        public FwpLanguages() : base()
        {
            // Presence(); // create others
            fwp.localizator.LocalizatorMinds.Languages = this;
        }

        public override IsoLanguages[] getSupportedLanguages()
        {
            return new IsoLanguages[]
            {
                IsoLanguages.en, IsoLanguages.fr,
            };
        }

    }
}