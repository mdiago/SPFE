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
using System.Dynamic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Runtime.Serialization.Json;
using System.Text;
using System.Xml;
using System.Xml.Linq;
using System.Xml.Serialization;

namespace SPFE.Net.Rest.Json.Parser
{

    /// <summary>
    /// Deserializador JSON compatible con las respuestas del backend Kivu.
    /// </summary>
    public class JsonParser
    {

        #region Variables Privadas de Instancia

        /// <summary>
        /// Resultado del análisis del documento.
        /// </summary>
        readonly object _Result;

        #endregion

        #region Constructores de Instancia

        /// <summary>
        /// Constructor.
        /// </summary>
        /// <param name="jsonText">Texto JSON.</param>
        public JsonParser(string jsonText)
        {

            if (jsonText == null)
                throw new ArgumentNullException(nameof(jsonText));

            var quotas = new XmlDictionaryReaderQuotas()
            {
                MaxDepth = 64,
                MaxStringContentLength = int.MaxValue,
                MaxArrayLength = int.MaxValue
            };

            using (var reader = JsonReaderWriterFactory.CreateJsonReader(
                Encoding.UTF8.GetBytes(jsonText), quotas))
                _Result = ReadValue(XElement.Load(reader));

        }

        #endregion

        #region Métodos Privados Estáticos

        /// <summary>
        /// Convierte un nodo de la representación XML interna de JSON.
        /// </summary>
        /// <param name="element">Nodo a convertir.</param>
        /// <returns>Valor deserializado.</returns>
        private static object ReadValue(XElement element)
        {

            switch ((string)element.Attribute("type"))
            {

                case "object":
                    IDictionary<string, object> result = new ExpandoObject();

                    foreach (var child in element.Elements())
                        result.Add((string)child.Attribute("item") ?? child.Name.LocalName, ReadValue(child));

                    return result;

                case "array":
                    return element.Elements().Select(ReadValue).ToList();
                case "null":
                    return null;
                case "boolean":
                    return bool.Parse(element.Value);
                case "number":
                    return decimal.Parse(element.Value, NumberStyles.Float, CultureInfo.InvariantCulture);
                case "string":
                case null:
                    return element.Value;
                default:
                    throw new FormatException("Tipo JSON desconocido.");

            }

        }

        /// <summary>
        /// Devuelve el nombre JSON asociado a una propiedad.
        /// </summary>
        /// <param name="property">Propiedad a examinar.</param>
        /// <returns>Nombre de la propiedad en JSON.</returns>
        private static string GetName(PropertyInfo property)
        {

            var attribute = property.GetCustomAttribute<JsonAttribute>();
            return string.IsNullOrEmpty(attribute?.Name) ? property.Name : attribute.Name;

        }

        /// <summary>
        /// Convierte un valor JSON al tipo solicitado.
        /// </summary>
        /// <param name="value">Valor deserializado.</param>
        /// <param name="type">Tipo de destino.</param>
        /// <returns>Valor convertido.</returns>
        private static object ConvertValue(object value, Type type)
        {

            if (value == null)
            {

                if (type.IsValueType && Nullable.GetUnderlyingType(type) == null)
                    throw new FormatException("Valor nulo para " + type.Name);

                return null;

            }

            type = Nullable.GetUnderlyingType(type) ?? type;
            if (type.IsInstanceOfType(value))
                return value;
            if (type == typeof(byte[]))
                return Convert.FromBase64String((string)value);
            if (type == typeof(Guid))
                return Guid.Parse((string)value);
            if (type == typeof(DateTime))
                return DateTime.Parse((string)value, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind);

            if (type.IsEnum)
            {

                foreach (var field in type.GetFields(BindingFlags.Public | BindingFlags.Static))
                {

                    var attribute = field.GetCustomAttribute<XmlEnumAttribute>();

                    if (attribute != null && attribute.Name == (string)value)
                        return field.GetValue(null);

                }

                return Enum.Parse(type, (string)value);

            }

            var list = value as IList;
            if (list != null && (type.IsArray || typeof(IList).IsAssignableFrom(type)))
            {

                var itemType = type.IsArray ? type.GetElementType() : type.GetGenericArguments()[0];
                if (type.IsArray)
                {

                    var array = Array.CreateInstance(itemType, list.Count);
                    for (int i = 0; i < list.Count; i++)
                        array.SetValue(ConvertValue(list[i], itemType), i);

                    return array;

                }

                var target = (IList)Activator.CreateInstance(type);
                foreach (var item in list)
                    target.Add(ConvertValue(item, itemType));

                return target;

            }

            var fields = value as IDictionary<string, object>;
            if (fields != null && typeof(JsonSerializable).IsAssignableFrom(type))
            {

                var properties = type.GetProperties(BindingFlags.Instance | BindingFlags.Public)
                    .Where(p => p.GetIndexParameters().Length == 0 &&
                        !(p.GetCustomAttribute<JsonAttribute>()?.JsonIgnore ?? false))
                    .ToArray();

                var constructor = type.GetConstructor(Type.EmptyTypes);
                object instance;
                var constructorFields = new HashSet<string>();

                if (constructor != null)
                    instance = constructor.Invoke(new object[0]);
                else
                {

                    var applicable = type.GetConstructors().Where(c => c.GetParameters().All(p =>
                        properties.Any(prop => string.Equals(prop.Name, p.Name, StringComparison.OrdinalIgnoreCase) &&
                            fields.ContainsKey(GetName(prop))))).ToArray();

                    if (applicable.Length != 1)
                        throw new NotSupportedException("Constructor JSON no inequívoco para " + type.Name);

                    constructor = applicable[0];
                    var arguments = constructor.GetParameters().Select(p =>
                    {

                        var property = properties.Single(prop =>
                            string.Equals(prop.Name, p.Name, StringComparison.OrdinalIgnoreCase));

                        var name = GetName(property);
                        constructorFields.Add(name);
                        return ConvertValue(fields[name], p.ParameterType);

                    }).ToArray();

                    instance = constructor.Invoke(arguments);

                }

                foreach (var property in properties)
                {

                    object current;
                    var name = GetName(property);
                    if (constructorFields.Contains(name) || !fields.TryGetValue(name, out current))
                        continue;

                    // No se modifican los identificadores ni los totales calculados.
                    if (property.GetSetMethod() != null)
                        property.SetValue(instance, ConvertValue(current, property.PropertyType));

                }

                return instance;

            }

            return Convert.ChangeType(value, type, CultureInfo.InvariantCulture);

        }

        #endregion

        #region Métodos Públicos de Instancia

        /// <summary>
        /// Devuelve el resultado dinámico de la deserialización.
        /// </summary>
        /// <returns>Objeto, lista o valor JSON.</returns>
        public dynamic GetResult()
        {

            return _Result;

        }

        /// <summary>
        /// Deserializa el documento a un objeto de destino.
        /// </summary>
        /// <typeparam name="T">Tipo de destino.</typeparam>
        /// <returns>Objeto deserializado.</returns>
        public T GetResult<T>()
        {

            return (T)ConvertValue(_Result, typeof(T));

        }

        #endregion

    }

}
