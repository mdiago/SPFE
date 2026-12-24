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
using System.Globalization;
using System.Reflection;
using System.Text;
using System.Xml.Serialization;

namespace SPFE.Net.Rest.Json
{

    /// <summary>
    /// Clase serializable en JSON según las convenciones del backend Kivu.
    /// </summary>
    public class JsonSerializable
    {

        #region Métodos Internos Estáticos

        /// <summary>
        /// Escapa una cadena según la sintaxis JSON.
        /// </summary>
        /// <param name="value">Cadena a serializar.</param>
        /// <returns>Cadena JSON entre comillas.</returns>
        internal static string Quote(string value)
        {

            var result = new StringBuilder("\"");
            foreach (var c in value)
            {

                switch (c)
                {
                    case '"': result.Append("\\\""); break;
                    case '\\': result.Append("\\\\"); break;
                    case '\b': result.Append("\\b"); break;
                    case '\f': result.Append("\\f"); break;
                    case '\n': result.Append("\\n"); break;
                    case '\r': result.Append("\\r"); break;
                    case '\t': result.Append("\\t"); break;
                    default:
                        if (c < 32 || char.IsSurrogate(c))
                            result.Append("\\u").Append(((int)c).ToString("x4", CultureInfo.InvariantCulture));
                        else
                            result.Append(c);
                        break;
                }

            }

            return result.Append('"').ToString();

        }

        #endregion

        #region Métodos Privados Estáticos

        /// <summary>
        /// Serializa un valor, incluyendo objetos y colecciones anidados.
        /// </summary>
        /// <param name="value">Valor a serializar.</param>
        /// <param name="depth">Profundidad del objeto.</param>
        /// <param name="serviceKey">Clave de acceso a sustituir en el objeto raíz.</param>
        /// <returns>Representación JSON del valor.</returns>
        private static string Serialize(object value, int depth, string serviceKey = null)
        {

            if (depth > 64)
                throw new InvalidOperationException("Profundidad JSON excesiva o referencia circular.");

            if (value == null)
                return "null";

            var type = value.GetType();

            if (value is string || value is char || value is Guid)
                return Quote(Convert.ToString(value, CultureInfo.InvariantCulture));
            if (value is bool)
                return (bool)value ? "true" : "false";
            if (value is DateTime)
                return Quote(((DateTime)value).ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture));
            if (value is byte[])
                return Quote(Convert.ToBase64String((byte[])value));

            if (type.IsEnum)
            {

                var field = type.GetField(value.ToString());
                var attribute = field == null ? null : field.GetCustomAttribute<XmlEnumAttribute>();
                return Quote(attribute == null ? value.ToString() : attribute.Name);

            }

            switch (Type.GetTypeCode(type))
            {

                case TypeCode.Byte:
                case TypeCode.SByte:
                case TypeCode.Int16:
                case TypeCode.UInt16:
                case TypeCode.Int32:
                case TypeCode.UInt32:
                case TypeCode.Int64:
                case TypeCode.UInt64:
                case TypeCode.Decimal:
                    return Convert.ToString(value, CultureInfo.InvariantCulture);
                case TypeCode.Double:
                    var d = (double)value;
                    if (double.IsNaN(d) || double.IsInfinity(d))
                        throw new InvalidOperationException("Número JSON no finito.");
                    return d.ToString("R", CultureInfo.InvariantCulture);
                case TypeCode.Single:
                    var f = (float)value;
                    if (float.IsNaN(f) || float.IsInfinity(f))
                        throw new InvalidOperationException("Número JSON no finito.");
                    return f.ToString("R", CultureInfo.InvariantCulture);

            }

            var result = new StringBuilder();

            if (value is JsonSerializable)
            {

                foreach (var property in type.GetProperties(BindingFlags.Instance | BindingFlags.Public))
                {

                    if (!property.CanRead || property.GetIndexParameters().Length != 0)
                        continue;

                    var attribute = property.GetCustomAttribute<JsonAttribute>();
                    if (attribute != null && attribute.JsonIgnore)
                        continue;

                    var current = depth == 0 && serviceKey != null && property.Name == "ServiceKey" ?
                        serviceKey : property.GetValue(value);

                    if (current == null)
                        continue;

                    if (attribute != null && attribute.ExcludeOnDefault &&
                        property.PropertyType.IsValueType &&
                        current.Equals(Activator.CreateInstance(property.PropertyType)))
                        continue;

                    var name = string.IsNullOrEmpty(attribute?.Name) ? property.Name : attribute.Name;

                    Append(result, Quote(name) + ":" + Serialize(current, depth + 1));

                }

                return "{" + result + "}";

            }

            var dictionary = value as IDictionary;
            if (dictionary != null)
            {

                foreach (DictionaryEntry item in dictionary)
                {

                    if (!(item.Key is string))
                        throw new NotSupportedException("Las claves JSON deben ser cadenas.");

                    Append(result, Quote((string)item.Key) + ":" + Serialize(item.Value, depth + 1));

                }

                return "{" + result + "}";

            }

            var list = value as IEnumerable;
            if (list != null)
            {

                foreach (var item in list)
                    Append(result, Serialize(item, depth + 1));

                return "[" + result + "]";

            }

            throw new NotSupportedException("Tipo no serializable en JSON: " + type.FullName);

        }

        /// <summary>
        /// Añade un elemento a una secuencia JSON.
        /// </summary>
        /// <param name="result">Secuencia de destino.</param>
        /// <param name="value">Elemento a añadir.</param>
        private static void Append(StringBuilder result, string value)
        {

            if (result.Length > 0)
                result.Append(',');

            result.Append(value);

        }

        #endregion

        #region Métodos Públicos de Instancia

        /// <summary>
        /// Representación JSON de la instancia.
        /// </summary>
        /// <returns>Texto JSON.</returns>
        public string ToJson()
        {

            return Serialize(this, 0);

        }

        #endregion

        #region Métodos Internos de Instancia

        /// <summary>
        /// Serializa la instancia utilizando la clave configurada sin modificar el objeto.
        /// </summary>
        /// <param name="serviceKey">Clave de acceso al API REST.</param>
        /// <returns>Texto JSON.</returns>
        internal string ToJson(string serviceKey)
        {

            return Serialize(this, 0, serviceKey);

        }

        #endregion

    }

}
