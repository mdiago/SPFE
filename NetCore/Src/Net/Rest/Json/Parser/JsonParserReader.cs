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
    serving SPFE XML data on the fly in a web application, shipping SPFE
    with a closed source product.
    
    For more information, please contact Irene Solutions SL. at this
    address: info@irenesolutions.com
 */

using System;
using System.Collections.Generic;
using System.Dynamic;
using SPFE.Net.Rest.Json.Parser.Lexer;
using SPFE.Net.Rest.Json.Parser.Lexer.Tokens;

namespace SPFE.Net.Rest.Json.Parser
{

    /// <summary>
    /// Lector de datos JSON a partir de los fragmentos del analizador léxico.
    /// </summary>
    internal class JsonParserReader
    {

        #region Variables Privadas de Instancia

        /// <summary>
        /// Fragmentos de texto obtenidos por el analizador léxico.
        /// </summary>
        readonly List<JsonToken> _Tokens;

        /// <summary>
        /// Índice del siguiente fragmento.
        /// </summary>
        int _CurrentIndex;

        /// <summary>
        /// Resultado de la lectura.
        /// </summary>
        object _Result;

        #endregion

        #region Constructores de Instancia

        /// <summary>
        /// Constructor.
        /// </summary>
        /// <param name="jsonLexer">Analizador léxico.</param>
        public JsonParserReader(JsonLexer jsonLexer)
        {

            _Tokens = jsonLexer.GetTokens();

        }

        #endregion

        #region Métodos Privados de Instancia

        /// <summary>
        /// Consume el siguiente fragmento si pertenece al tipo indicado.
        /// </summary>
        private bool Consume<T>() where T : JsonToken
        {

            if (_CurrentIndex >= _Tokens.Count || !(_Tokens[_CurrentIndex] is T))
                return false;

            _CurrentIndex++;
            return true;

        }

        /// <summary>
        /// Exige un fragmento del tipo indicado.
        /// </summary>
        private void Expect<T>() where T : JsonToken
        {

            if (!Consume<T>())
                throw new FormatException("Fragmento JSON inesperado: se esperaba " + typeof(T).Name + ".");

        }

        /// <summary>
        /// Carga un objeto JSON.
        /// </summary>
        private ExpandoObject LoadObject(int depth)
        {

            var result = new ExpandoObject();
            var fields = (IDictionary<string, object>)result;

            if (Consume<JsonRightBrace>())
                return result;

            do
            {

                if (_CurrentIndex >= _Tokens.Count || !(_Tokens[_CurrentIndex] is JsonString))
                    throw new FormatException("Se esperaba un nombre de propiedad JSON.");

                var key = ((JsonString)_Tokens[_CurrentIndex++]).GetText();
                Expect<JsonColon>();

                if (fields.ContainsKey(key))
                    throw new FormatException("Nombre de propiedad JSON duplicado.");

                fields.Add(key, ReadValue(depth + 1));

            } while (Consume<JsonComma>());

            Expect<JsonRightBrace>();
            return result;

        }

        /// <summary>
        /// Carga una colección JSON.
        /// </summary>
        private List<object> LoadArray(int depth)
        {

            var result = new List<object>();

            if (Consume<JsonRightBracket>())
                return result;

            do
            {

                result.Add(ReadValue(depth + 1));

            } while (Consume<JsonComma>());

            Expect<JsonRightBracket>();
            return result;

        }

        /// <summary>
        /// Lee un valor JSON, incluidos objetos y colecciones anidados.
        /// </summary>
        private object ReadValue(int depth)
        {

            if (depth > 64)
                throw new FormatException("Profundidad JSON excesiva.");

            if (Consume<JsonLeftBrace>())
                return LoadObject(depth);

            if (Consume<JsonLeftBracket>())
                return LoadArray(depth);

            if (_CurrentIndex >= _Tokens.Count)
                throw new FormatException("Se esperaba un valor JSON.");

            var token = _Tokens[_CurrentIndex++];

            if (token is JsonString || token is JsonNumber || token is JsonTrue ||
                token is JsonFalse || token is JsonNull)
                return token.Covert();

            throw new FormatException("Se esperaba un valor JSON.");

        }

        #endregion

        #region Métodos Públicos de Instancia

        /// <summary>
        /// Ejecuta la lectura del documento completo.
        /// </summary>
        /// <returns>Número de fragmentos consumidos.</returns>
        public int Read()
        {

            _CurrentIndex = 0;
            _Result = ReadValue(0);

            if (_CurrentIndex != _Tokens.Count)
                throw new FormatException("Contenido inesperado después del valor JSON.");

            return _CurrentIndex;

        }

        /// <summary>
        /// Devuelve el resultado de la deserialización.
        /// </summary>
        internal object GetResult()
        {

            return _Result;

        }

        #endregion

    }

}
