using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

using Core;

using Unity.Burst;
using Unity.Collections;
using Unity.Entities;
using Unity.Jobs;
using Unity.Jobs.LowLevel.Unsafe;

using UnityEngine;

namespace Input
{
    public class Commander : ResourceLoader
    {
        [Space]
        [SerializeField] string JSONFolder = "Input";

        [Space]
        [SerializeField] Processor[] Processors;

        int Index = 0;

        NativeList<Command.Key> Keys;
        List<Command> Commands = new List<Command>();

        [Space]
        [SerializeField] string[] Trimming;

        async void Start()
        {
            Sys.Add(new StructedPerform { _Data = new NativeList<StructedPerform.Data>(Allocator.Persistent) }, World.DefaultGameObjectInjectionWorld.EntityManager);

            await LoadCommands();

            var allCommands = new AllCommands();
            for (int c = 0; c < Commands.Count; c++)
                if (Commands[c].IsPublic)
                {
                    var phrases = Commands[c].GetPhrases();
                    if (phrases != null)
                        allCommands.Phrases.AddRange(phrases);
                }

            var path = Path.Combine(Application.persistentDataPath, JSONFolder);
            File.WriteAllText(Path.Combine(path, "AllCommands.json"), JsonUtility.ToJson(allCommands, true));
        }
        void OnDestroy()
        {
            if (Keys.IsCreated)
                Keys.Dispose();
        }

        public async Task LoadCommands()
        {
            Index = 0;

            if (Keys.IsCreated)
                Keys.Clear();
            else
                Keys = new NativeList<Command.Key>(Allocator.Persistent);

            Commands.Clear();

            var path = Path.Combine(Application.persistentDataPath, JSONFolder);
            var folders = new List<string>();
            for (int p = 0; p < Processors.Length; p++)
            {
                var processor = Processors[p];
                await AddCommand(processor.Command);

                if (!string.IsNullOrEmpty(processor.JSONPath) &&
                     !folders.Contains(processor.JSONPath))
                {
                    folders.Add(processor.JSONPath);

                    var folder = Path.Combine(path, processor.JSONPath);
                    if (!Directory.Exists(folder))
                    {
                        Directory.CreateDirectory(folder);

                        continue;
                    }

                    var files = Directory.GetFiles(folder, "*.json", SearchOption.AllDirectories);
                    if (files == null || files.Length == 0)
                        continue;

                    var type = processor.Command.GetType();
                    for (int f = 0; f < files.Length; f++)
                        await AddCommand(await LoadCommand(files[f], type));
                }
            }

            async Task<Command> LoadCommand(string file, Type type)
            {
                var text = await File.ReadAllTextAsync(file);
                if (!string.IsNullOrEmpty(text))
                {
                    var obj = JsonUtility.FromJson(text, type);

                    return obj as Command;
                }

                return null;
            }
        }
        public async Task AddCommand(Command command)
        {
            await Task.Delay(32);

            var keys = command.GetKeys(Index++);
            if (keys != null)
                Keys.AddRange(keys);

            Commands.Add(command);

            Log.Info(this, $"Added Command of Type: {command.GetType().FullName}");
        }

        public Command.Response Process(ref string input) => Process(ref input, false);
        public Command.Response Process(ref string line, bool isInternal = true)
        {
            var response = Command.Response.Nominal;
            var data = new string(line);

            data = data.ToLower();
            for (int t = 0; t < Trimming.Length; t++)
                data = data.Replace(Trimming[t], "");

            var message = new NativeList<int>(Allocator.TempJob);
            var arr = data.Split();
            for (int a = 0; a < arr.Length; a++)
            {
                var sub = arr[a];
                if (sub.Contains("<") || sub.Contains(">") || string.IsNullOrEmpty(sub))
                    continue;

                message.Add(sub.GetHashCode());
            }

            if (message.Length > 0)
            {
                Log.Info(this, $"Processing Message Data:\n{data}");

                var stream = new NativeStream(Keys.Length, Allocator.TempJob);

                new KeyJob
                {
                    IsInternal = isInternal,

                    Keys = Keys,
                    Message = message,

                    Writer = stream.AsWriter()
                }
                .Schedule(Keys.Length, Keys.Length / JobsUtility.JobWorkerCount)
                .Complete();

                var reader = stream.AsReader();
                var list = new List<Command.Key>();
                for (int f = 0; f < reader.ForEachCount; f++)
                {
                    reader.BeginForEachIndex(f);
                    while (reader.RemainingItemCount > 0)
                    {
                        reader.Read<bool>();

                        list.Add(Keys[f]);
                    }
                    reader.EndForEachIndex();
                }

                stream.Dispose();

                list = list.OrderByDescending(x => x.Priority).ToList();
                for (int l = 0; l < list.Count; l++)
                {
                    var key = list[l];
                    if (Commands[key.CommandIndex].Call(ref line, ref response, key))
                        break;
                }
            }
            else
                Log.Info(this, $"Data Message is empty!");

            message.Dispose();

            return response;
        }

        [BurstCompile]
        struct KeyJob : IJobParallelFor
        {
            [ReadOnly] public bool IsInternal;

            [ReadOnly] public NativeList<Command.Key> Keys;
            [ReadOnly, NativeDisableParallelForRestriction] public NativeList<int> Message;

            public NativeStream.Writer Writer;

            public void Execute(int index)
            {
                var key = Keys[index];
                if (!IsInternal && !key.IsPublic)
                    return;

                var isFits = false;
                switch (key.CompareType)
                {
                    case Command.Key.Type.ByFirst:
                    isFits = Message[0] == key.Cuts[0];
                    break;

                    case Command.Key.Type.ByAll:
                    isFits = true;
                    for (int c = 0; c < key.Cuts.Length; c++)
                    {
                        isFits &= Contains(key.Cuts[c]);

                        if (!isFits)
                            break;
                    }
                    break;

                    case Command.Key.Type.ByAny:
                    for (int c = 0; c < key.Cuts.Length; c++)
                        isFits |= Contains(key.Cuts[c]);
                    break;
                }

                if (isFits)
                {
                    Writer.BeginForEachIndex(index);
                    Writer.Write(true);
                    Writer.EndForEachIndex();
                }
            }

            bool Contains(int id)
            {
                for (int m = 0; m < Message.Length; m++)
                    if (Message[m] == id)
                        return true;

                return false;
            }
        }

        [Serializable]
        public class AllCommands
        {
            public List<string> Phrases = new List<string>();
        }

#if UNITY_EDITOR
        protected override void LoadResources() => Load<Processor>(ref Processors);
#endif
    }
}