using System.Collections.Generic;

using Core;

using Unity.Collections;
using Unity.Entities;

using UnityEngine.InputSystem;

namespace Input
{
    [UpdateInGroup(typeof(InputSystemGroup))]
    public partial class CollectSystem : UnmanagedSingletonSystem<StructedPerform>
    {
        Dictionary<int, string> OuterMap = new Dictionary<int, string>();

        protected override void GetRef() { }
        protected override void Proceed()
        {
            for (int d = 0; d < Value.ValueRO._Data.Count; d++)
                if (OuterMap.TryGetValue(Value.ValueRO._Data[d].Key, out var name))
                    Log.Warning(this, $"Outer Input '{name}' was not released previous Frame!");

            Value.ValueRW._Data.Clear();

            var keyboard = Keyboard.current;
            if (keyboard != null)
                for (int k = 0; k < keyboard.allKeys.Count; k++)
                {
                    var key = keyboard.allKeys[k];
                    if (key == null)
                        continue;

                    if (key.wasPressedThisFrame)
                        Value.ValueRW._Data.Add(new StructedPerform.Data
                        {
                            Key = key.keyCode.ToString().ToLower().GetHashCode(),
                            _Type = StructedPerform.Data.Type.Down
                        });
                    else if (key.wasReleasedThisFrame)
                        Value.ValueRW._Data.Add(new StructedPerform.Data
                        {
                            Key = key.keyCode.ToString().ToLower().GetHashCode(),
                            _Type = StructedPerform.Data.Type.Up
                        });
                    else if (key.isPressed)
                        Value.ValueRW._Data.Add(new StructedPerform.Data
                        {
                            Key = key.keyCode.ToString().ToLower().GetHashCode(),
                            _Type = StructedPerform.Data.Type.Hold
                        });
                }

            var query = EntityManager.CreateEntityQuery(typeof(StructedInput));
            if (!query.IsEmpty)
            {
                var entities = query.ToEntityArray(Allocator.Temp);
                for (int e = 0; e < entities.Length; e++)
                {
                    var input = EntityManager.GetComponentData<StructedInput>(entities[e]);

                    var title = input.Title.ToString();
                    var key = title.ToLower().GetHashCode();
                    if (!OuterMap.TryGetValue(key, out var name))
                        OuterMap[key] = title;

                    Value.ValueRW._Data.Add(new StructedPerform.Data
                    {
                        Key = key,
                        _Type = StructedPerform.Data.Type.Outer,
                        Input = input,
                    });
                }

                EntityManager.DestroyEntity(query);
            }
        }
    }

    #region PERFORM
    public struct StructedPerform : IComponentData
    {
        public NativeList<Data> _Data;

        public struct Data
        {
            public int Key;
            public Type _Type;
            public StructedInput Input;

            public enum Type : byte
            {
                Null = 0,
                Down = 1,
                Hold = 2,
                Up = 3,
                Outer = 4,
            }
        }
    }
    #endregion
}