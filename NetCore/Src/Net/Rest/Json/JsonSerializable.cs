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

using SPFE.Net.Rest.Json.Serializer;
using System;
using System.Reflection;
using System.Text;

namespace SPFE.Net.Rest.Json
{

    /// <summary>
    /// Clase serializable en JSON.
    /// </summary>
    public class JsonSerializable
    {

        #region Métodos Internos de Instancia

        /// <summary>
        /// Serializa las propiedades de la instancia.
        /// </summary>
        /// <param name="depth">Profundidad del objeto.</param>
        /// <param name="serviceKey">Clave de acceso a sustituir en el objeto raíz.</param>
        /// <returns>Texto JSON.</returns>
        internal string ToJsonCore(int depth, string serviceKey = null)
        {

            var result = new StringBuilder();

            foreach (var pInf in GetType().GetProperties(BindingFlags.Instance | BindingFlags.Public))
            {

                if (pInf.GetGetMethod() == null || pInf.GetIndexParameters().Length != 0)
                    continue;

                var attribute = pInf.GetCustomAttribute<JsonAttribute>();

                if (attribute != null && attribute.JsonIgnore)
                    continue;

                var value = depth == 0 && serviceKey != null && pInf.Name == "ServiceKey" ?
                    serviceKey : pInf.GetValue(this);

                var json = new JsonSerializer(pInf, value).ToJson(depth);

                if (json != null)
                    JsonSerializer.Append(result, json);

            }

            return "{" + result + "}";

        }

        /// <summary>
        /// Serializa la instancia sin modificar la clave de acceso original.
        /// </summary>
        /// <param name="serviceKey">Clave de acceso al API REST.</param>
        /// <returns>Texto JSON.</returns>
        internal string ToJson(string serviceKey)
        {

            return ToJsonCore(0, serviceKey);

        }

        #endregion

        #region Métodos Públicos de Instancia

        /// <summary>
        /// Representación de la instancia en formato JSON.
        /// </summary>
        /// <returns>Texto JSON.</returns>
        public string ToJson()
        {

            return ToJsonCore(0);

        }

        #endregion

    }

}
