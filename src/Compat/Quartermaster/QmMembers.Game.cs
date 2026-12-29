using System;
using System.Collections.Generic;
using System.Reflection;

namespace RimWorldAccess
{
    /// <summary>The named members of one Quartermaster type, each resolved through the surface once and read or written by name.</summary>
    internal sealed class QmMembers
    {
        private readonly Dictionary<string, MemberInfo> members = new Dictionary<string, MemberInfo>();
        private readonly Dictionary<string, MethodInfo> methods = new Dictionary<string, MethodInfo>();

        public readonly Type Type;

        public QmMembers(ReflectionSurface surface, string typeName, string[] members, string[] methods = null)
        {
            Type = surface.Type(typeName);
            foreach (string name in members)
                this.members[name] = surface.FieldOrProperty(Type, name);
            foreach (string name in methods ?? Array.Empty<string>())
                this.methods[name] = surface.Method(Type, name);
        }

        /// <summary>Binds one overload of an overloaded method.</summary>
        public void Overload(ReflectionSurface surface, string key, string name, params Type[] parameters)
        {
            methods[key] = surface.Method(Type, name, parameters);
        }

        public MethodInfo Method(string name)
        {
            return methods[name];
        }

        public Type FieldTypeOf(string name)
        {
            return ((FieldInfo)members[name]).FieldType;
        }

        public T Get<T>(object instance, string name)
        {
            return ReflectionSurface.ValueOf(members[name], instance) is T value ? value : default(T);
        }

        /// <summary>Writes a field. Each caller names the inline mod code its write mirrors.</summary>
        public void Set(object instance, string name, object value)
        {
            // MUTATION-C: mirrors the Quartermaster draw code cited at each call site; its controls write these fields inline while drawing.
            ((FieldInfo)members[name]).SetValue(instance, value);
        }

        public object Call(object instance, string name, params object[] args)
        {
            return methods[name].Invoke(instance, args);
        }

        public T Call<T>(object instance, string name, params object[] args)
        {
            return methods[name].Invoke(instance, args) is T value ? value : default(T);
        }
    }
}
