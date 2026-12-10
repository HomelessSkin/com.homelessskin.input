using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;
using Unity.Entities;

namespace Input
{
    public struct StructedInput : IComponentData
    {
        public FixedString64Bytes Title;
        public Type Appearance;
        public FixedBytes4094 Payload;

        public enum Type : byte
        {
            Default = 0,

        }

        public T Unpack<T>() => UnsafeUtility.As<FixedBytes4094, T>(ref Payload);

        /// <summary>
        /// ето здвиг нахуй
        /// </summary>
        public static void Send<T>(string title, T payload, Type appearance = Type.Default)
        {
            var manager = World.DefaultGameObjectInjectionWorld.EntityManager;
            manager.AddComponentData(manager.CreateEntity(), Pack(title, payload, appearance));
        }
        public static StructedInput Pack<T>(string title, T payload, Type appearance = Type.Default) =>
            new StructedInput
            {
                Title = title,
                Appearance = appearance,
                Payload = UnsafeUtility.As<T, FixedBytes4094>(ref payload)
            };
    }
}