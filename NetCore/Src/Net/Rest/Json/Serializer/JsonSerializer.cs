/*
    This file is part of the SPFE (R) project.
    Copyright (c) 2025-2026 Irene Solutions SL
    Authors: Irene Solutions SL.

    This program is free software; you can redistribute it and/or modify
    it under the terms of the GNU Affero General Public License version 3
    as published by the Free Software Foundation with the addition of the
    following permission added to Section 15 as permitted in Section 7(a):
    FOR ANY PART OF THE COVERED WORK IN WHICH THE COPYRIGHT IS OWNED BY
    IRENE SOLUTIONS SL. IRENE SOLUTIONS SL DISCLAIMS THE WARRANTY OF NON INFRINGEMENT
    OF THIRD PARTY RIGHTS
    
    This program is distributed in the hope that it will be useful, but
    WITHOUT ANY WARRANTY; without even the implied warranty of MERCHANTABILITY
    or FITNESS FOR A PARTICULAR PURPOSE.
    See the GNU Affero General Public License for more details.
    You should have received a copy of the GNU Affero General Public License
    along with this program; if not, see http://www.gnu.org/licenses or write to
    the Free Software Foundation, Inc., 51 Franklin Street, Fifth Floor,
    Boston, MA, 02110-1301 USA, or download the license from the following URL:
        http://www.irenesolutions.com/terms-of-use.pdf
    
    The interactive user interfaces in modified source and object code versions
    of this program must display Appropriate Legal Notices, as required under
    Section 5 of the GNU Affero General Public License.
    
    You can be released from the requirements of the license by purchasing
    a commercial license. Buying such a license is mandatory as soon as you
    develop commercial activities involving the SPFE software without
    disclosing the source code of your own applications.
    These activities include: offering paid services to customers as an ASP,
    serving SPFE services on the fly in a web application, 
    shipping SPFE with a closed source product.
    
    For more information, please contact Irene Solutions SL. at this
    address: info@irenesolutions.com
 */

using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Text;
using System.Xml.Serialization;

namespace SPFE.Net.Rest.Json.Serializer
{

    /// <summary>
    /// Selecciona el serializador adecuado para cada valor JSON.
    /// </summary>
    internal class JsonSerializer
    {

        #region Variables Privadas Estáticas

        /// <summary>
        /// Diccionario de serializadores por tipo de valor.
        /// </summary>
        static readonly Dictionary<Type, IJsonSerializer> _SerializersByType = new Dictionary<Type, IJsonSerializer>()
        {
            { typeof(byte),     new JsonIntSerializer() },
            { typeof(sbyte),    new JsonIntSerializer() },
            { typeof(short),    new JsonIntSerializer() },
            { typeof(ushort),   new JsonIntSerializer() },
            { typeof(int),      new JsonIntSerializer() },
            { typeof(uint),     new JsonIntSerializer() },
            { typeof(long),     new JsonIntSerializer() },
            { typeof(ulong),    new JsonIntSerializer() },
            { typeof(decimal),  new JsonDecimalSerializer() },
            { typeof(double),   new JsonDecimalSerializer() },
            { typeof(float),    new JsonDecimalSerializer() },
            { typeof(string),   new JsonStringSerializer() },
            { typeof(char),     new JsonStringSerializer() },
            { typeof(Guid),     new JsonStringSerializer() },
            { typeof(DateTime), new JsonDateTimeSerializer() },
            { typeof(byte[]),   new JsonByteArraySerializer() },
            { typeof(bool),     new JsonBooleanSerializer() }
        };

        #endregion

        #region Variables Privadas de Instancia

        /// <summary>
        /// Información de la propiedad.
        /// </summary>
        readonly PropertyInfo _PInf;

        /// <summary>
        /// Nombre de la propiedad.
        /// </summary>
        readonly string _PName;

        /// <summary>
        /// Valor a serializar.
        /// </summary>
        readonly object _Value;

        #endregion

        #region Propiedades Privadas de Instancia

        /// <summary>
        /// Atributo de serialización JSON.
        /// </summary>
        internal JsonAttribute Attribute => _PInf?.GetCustomAttribute<JsonAttribute>();

        /// <summary>
        /// Clave del valor para la serialización.
        /// </summary>
        internal string Key => new JsonStringSerializer().ToJson(
            string.IsNullOrEmpty(Attribute?.Name) ? (_PInf?.Name ?? _PName) : Attribute.Name);

        #endregion

        #region Constructores de Instancia

        /// <summary>
        /// Constructor para una propiedad.
        /// </summary>
        internal JsonSerializer(PropertyInfo pInf, object value)
        {

            _PInf = pInf;
            _Value = value;

        }

        /// <summary>
        /// Constructor para un valor con nombre opcional.
        /// </summary>
        internal JsonSerializer(string pName, object value)
        {

            _PName = pName;
            _Value = value;

        }

        #endregion

        #region Métodos Internos Estáticos

        /// <summary>
        /// Añade un elemento a una secuencia JSON.
        /// </summary>
        internal static void Append(StringBuilder result, string value)
        {

            if (result.Length > 0)
                result.Append(',');

            result.Append(value);

        }

        /// <summary>
        /// Serializa un valor, incluidos objetos y colecciones anidados.
        /// </summary>
        internal static string SerializeValue(object value, int depth)
        {

            if (depth > 64)
                throw new InvalidOperationException("Profundidad JSON excesiva o referencia circular.");

            if (value == null)
                return "null";

            var type = value.GetType();
            IJsonSerializer serializer;

            if (_SerializersByType.TryGetValue(type, out serializer))
                return serializer.ToJson(value);

            if (type.IsEnum)
            {

                var field = type.GetField(value.ToString());
                return new JsonEnumSerializer(field?.GetCustomAttribute<XmlEnumAttribute>()?.Name).ToJson(value);

            }

            var serializable = value as JsonSerializable;

            if (serializable != null)
                return serializable.ToJsonCore(depth);

            var result = new StringBuilder();
            var dictionary = value as IDictionary<string, object>;

            if (dictionary != null)
            {

                foreach (var item in dictionary)
                    Append(result, new JsonStringSerializer().ToJson(item.Key) + ":" + SerializeValue(item.Value, depth + 1));

                return "{" + result + "}";

            }

            var entries = value as IDictionary;

            if (entries != null)
            {

                foreach (DictionaryEntry item in entries)
                {

                    if (!(item.Key is string))
                        throw new NotSupportedException("Las claves JSON deben ser cadenas.");

                    Append(result, new JsonStringSerializer().ToJson(item.Key) + ":" + SerializeValue(item.Value, depth + 1));

                }

                return "{" + result + "}";

            }

            var list = value as IEnumerable;

            if (list != null)
            {

                foreach (var item in list)
                    Append(result, SerializeValue(item, depth + 1));

                return "[" + result + "]";

            }

            return new JsonDefaulSerializer().ToJson(value);

        }

        #endregion

        #region Métodos Públicos de Instancia

        /// <summary>
        /// Devuelve la representación JSON de la propiedad o valor.
        /// </summary>
        public string ToJson(int depth = 0)
        {

            if (_PInf == null && string.IsNullOrEmpty(_PName))
                return SerializeValue(_Value, depth);

            if (_Value == null || (Attribute?.JsonIgnore ?? false))
                return null;

            if ((Attribute?.ExcludeOnDefault ?? false) && _PInf.PropertyType.IsValueType &&
                _Value.Equals(Activator.CreateInstance(_PInf.PropertyType)))
                return null;

            return Key + ":" + SerializeValue(_Value, depth + 1);

        }

        #endregion

    }

}
