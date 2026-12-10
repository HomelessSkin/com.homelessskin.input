using System;
using System.IO;
using System.Text.RegularExpressions;

using Core;

using Unity.Collections;

using UnityEngine;

namespace Input
{
    [CreateAssetMenu(fileName = "Sound Alert", menuName = "Input/Processors/Sound Alert")]
    public class SoundAlert : Processor
    {
        public override string JSONPath => "Sound Alerts/Commands/";

        public override Command Command => command;

        [Space]
        public SoundAlertCommand command;
    }

    [Serializable]
    public class SoundAlertCommand : Command
    {
        [Space]
        [LogInfo] public string Folder;

        [Space]
        [Tooltip("Maximum 6-7 Words a Key")]
        [LogInfo] public Input.Key[] Keys;

        [Space]
        [LogInfo] public Clip[] Clips;

        public override Key[] GetKeys(int index)
        {
            var keys = new Key[Keys.Length];
            for (int k = 0; k < Keys.Length; k++)
            {
                var key = Keys[k];
                var cuts = new FixedList32Bytes<int>();
                for (int c = 0; c < key.Cuts.Length; c++)
                    cuts.Add(key.Cuts[c].ToLower().GetHashCode());

                keys[k] = new Key
                {
                    CompareType = Key.Type.ByAll,
                    IsPublic = IsPublic,
                    CommandIndex = index,
                    Index = k,
                    Priority = Priority,

                    Cuts = cuts,
                };
            }

            return keys;
        }
        public override string[] GetPhrases()
        {
            var phrases = new string[Keys.Length];
            for (int k = 0; k < Keys.Length; k++)
            {
                var key = Keys[k];
                var phrase = "";
                for (int c = 0; c < key.Cuts.Length; c++)
                    phrase += @$"{key.Cuts[c]} ";

                phrases[k] = phrase;
            }

            return phrases;
        }

        protected override void Invoke(ref string data, ref Response response, Key key)
        {
            var Key = Keys[key.Index];
            for (int c = 0; c < Key.Cuts.Length; c++)
            {
                var pattern = $@"(?<!\w){Regex.Escape(Key.Cuts[c])}(?!\w)";

                data = Regex.Replace(
                    data,
                    pattern,
                    m => $"<b><gradient=Polar>{m.Value.ToUpper()}</gradient></b>",
                    RegexOptions.IgnoreCase
                );
            }

            var index = 0;
            if (Clips.Length > 1)
                index = UnityEngine.Random.Range(0, Clips.Length);

            var clip = new Clip(Clips[index]);
            clip.Path = Path.Combine(Application.persistentDataPath, $"Input/Sound Alerts/{Folder}/{clip.Path}.mp3");

            StructedInput.Send<Clip>("Sound Alert", clip);

            response = Response.SoundAlert;
        }
    }
}