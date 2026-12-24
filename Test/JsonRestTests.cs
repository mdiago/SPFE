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

using Microsoft.VisualStudio.TestTools.UnitTesting;
using SPFE.Business.Invoice;
using SPFE.Net.Rest;
using SPFE.Net.Rest.Json;
using SPFE.Net.Rest.Json.Kivu;
using SPFE.Net.Rest.Json.Parser;
using SPFE.Net.Rest.List;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using System.Xml.Serialization;

namespace SPFE.Test
{

    /// <summary>
    /// Pruebas del contrato JSON y del cliente REST sin acceder a Internet.
    /// </summary>
    [TestClass]
    public class JsonRestTests
    {

        /// <summary>
        /// Objeto que permite comprobar la serialización de colecciones y propiedades.
        /// </summary>
        public class Sample : JsonSerializable
        {

            /// <summary>Objeto anidado.</summary>
            [Json(Name = "Nested")]
            public Party Party { get; set; }

            /// <summary>Datos binarios.</summary>
            public byte[] Bytes { get; set; }

            /// <summary>Lista con valores primitivos y nulos.</summary>
            public List<string> Values { get; set; }

            /// <summary>Indicador con valor explícito.</summary>
            public bool Indicator { get; set; }

            /// <summary>Propiedad excluida.</summary>
            [Json(JsonIgnore = true)]
            public List<string> Secret { get; set; }

        }

        /// <summary>
        /// Objeto para comprobar los tipos numéricos y las opciones de serialización.
        /// </summary>
        public class NumericSample : JsonSerializable
        {

            /// <summary>Importe decimal de máxima precisión.</summary>
            public decimal Amount { get; set; }

            /// <summary>Número entero sin signo.</summary>
            public ulong Number { get; set; }

            /// <summary>Valor omitido si es el predeterminado.</summary>
            [Json(ExcludeOnDefault = true)]
            public int Optional { get; set; }

            /// <summary>Valor nullable informado explícitamente.</summary>
            [Json(ExcludeOnDefault = true)]
            public int? Explicit { get; set; }

            /// <summary>Enumeración con código XML.</summary>
            public SampleCode Code { get; set; }

            /// <summary>Valores de un diccionario.</summary>
            public Dictionary<string, decimal> Values { get; set; }

        }

        /// <summary>
        /// Códigos de ejemplo.
        /// </summary>
        public enum SampleCode
        {

            /// <summary>Código de ejemplo.</summary>
            [XmlEnum("01")]
            First

        }

        /// <summary>
        /// Comprueba los nombres de Kivu, importes, fechas y caracteres escapados.
        /// </summary>
        [TestMethod]
        public void InvoiceJson_RoundTrip()
        {

            var invoice = new Invoice(" 2026/001 ", new DateTime(2026, 12, 24), "b12345678")
            {
                SellerName = "Empresa \"A\"\\\nÑ",
                BuyerID = "B87654321",
                CurrencyID = "EUR",
                TaxItems = new List<TaxItem> { new TaxItem { TaxClass = "TO", TaxRate = 0, TaxBase = 12.34m } }
            };

            var previous = CultureInfo.CurrentCulture;

            try
            {

                CultureInfo.CurrentCulture = new CultureInfo("es-ES");
                var json = invoice.ToJson();
                StringAssert.Contains(json, "\"CompanyName\"");
                StringAssert.Contains(json, "\"TaxBase\":12.34");
                StringAssert.Contains(json, "\"TaxRate\":0");
                StringAssert.Contains(json, "2026-12-24T00:00:00Z");
                var copy = new JsonParser(json).GetResult<Invoice>();
                Assert.AreEqual(invoice.InvoiceID, copy.InvoiceID);
                Assert.AreEqual(invoice.SellerName, copy.SellerName);
                Assert.AreEqual(invoice.SellerID, copy.SellerID);
                Assert.AreEqual(invoice.BuyerID, copy.BuyerID);
                Assert.AreEqual(invoice.InvoiceDate.Date, copy.InvoiceDate.Date);
                Assert.AreEqual(12.34m, copy.TaxItems[0].TaxBase);

            }
            finally
            {

                CultureInfo.CurrentCulture = previous;

            }

        }

        /// <summary>
        /// Comprueba la serialización de objetos anidados, listas y binarios.
        /// </summary>
        [TestMethod]
        public void Json_HandlesNestedAndIgnoredProperties()
        {

            var input = new Sample()
            {
                Party = new Party { PartyName = "Test" },
                Bytes = new byte[] { 1, 2, 3 },
                Values = new List<string> { "a", null, "b" },
                Secret = new List<string> { "confidencial" }
            };

            var json = input.ToJson();
            StringAssert.Contains(json, "\"Nested\":{");
            StringAssert.Contains(json, "\"Indicator\":false");
            Assert.IsFalse(json.Contains("confidencial"));
            var output = new JsonParser(json).GetResult<Sample>();
            Assert.AreEqual("Test", output.Party.PartyName);
            CollectionAssert.AreEqual(input.Bytes, output.Bytes);
            CollectionAssert.AreEqual(input.Values, output.Values);

        }

        /// <summary>
        /// Comprueba números y objetos vacíos en respuestas de Kivu.
        /// </summary>
        [TestMethod]
        public void Json_ParsesDynamicResponse()
        {

            dynamic result = new JsonParser("{\"ok\":true,\"amount\":1.25e2,\"empty\":{},\"list\":[[],null,{\"x\":3}]}").GetResult();

            Assert.AreEqual(true, (bool)result.ok);
            Assert.AreEqual(125m, (decimal)result.amount);
            Assert.AreEqual(0, ((IDictionary<string, object>)result.empty).Count);
            Assert.AreEqual(3, ((List<object>)result.list).Count);

        }

        /// <summary>
        /// Comprueba precisión decimal, enteros, valores predeterminados y enumeraciones.
        /// </summary>
        [TestMethod]
        public void Json_PreservesNumericPrecisionAndAttributes()
        {

            var input = new NumericSample()
            {
                Amount = 12345678901234567890.12345678m,
                Number = ulong.MaxValue,
                Explicit = 0,
                Values = new Dictionary<string, decimal> { { "a\"b", 1.20m } }
            };

            var json = input.ToJson();
            StringAssert.Contains(json, "\"Amount\":12345678901234567890.12345678");
            StringAssert.Contains(json, "\"Number\":18446744073709551615");
            StringAssert.Contains(json, "\"Explicit\":0");
            StringAssert.Contains(json, "\"Code\":\"01\"");
            Assert.IsFalse(json.Contains("\"Optional\""));

            var result = new JsonParser(json).GetResult<NumericSample>();
            Assert.AreEqual(input.Amount, result.Amount);
            Assert.AreEqual(input.Number, result.Number);
            Assert.AreEqual(input.Explicit, result.Explicit);
            Assert.AreEqual(input.Code, result.Code);
            Assert.AreEqual(1.20m, result.Values["a\"b"]);

        }

        /// <summary>
        /// Comprueba espacios, escapes, Unicode y valores raíz.
        /// </summary>
        [TestMethod]
        public void Json_ParsesEscapesAndRootValues()
        {

            Assert.AreEqual("C:\\", new JsonParser("\"C:\\\\\"").GetResult<string>());
            Assert.AreEqual("A\n\t\r\b\f/\"\\ñ😀",
                new JsonParser("\"A\\n\\t\\r\\b\\f\\/\\\"\\\\\\u00f1\\uD83D\\uDE00\"").GetResult<string>());
            Assert.AreEqual(-125m, new JsonParser(" \r\n -1.25e+2 \t").GetResult<decimal>());
            Assert.IsNull(new JsonParser("null").GetResult<object>());
            CollectionAssert.AreEqual(new[] { 1, 2 }, new JsonParser("[1, 2]").GetResult<int[]>());
            Assert.AreEqual("2026-12-24T00:00:00Z",
                new JsonParser("\"2026-12-24T00:00:00Z\"").GetResult<string>());

        }

        /// <summary>
        /// Comprueba el rechazo de documentos JSON mal formados.
        /// </summary>
        [TestMethod]
        public void Json_RejectsMalformedDocuments()
        {

            var invalid = new[]
            {
                "", "{", "[", "true false", "01", "1.", "1e", "tru", "falsE",
                "{\"a\":1,}", "[1,]", "{\"a\":1 \"b\":2}", "{\"a\":1,\"a\":2}",
                "{\"a\":}", "\"unterminated", "\"\\q\"", "\"\\u12\"",
                "\"a\nb\"", new string('[', 66) + new string(']', 66)
            };

            foreach (var json in invalid)
                Assert.ThrowsException<FormatException>(() => new JsonParser(json), json);

        }

        /// <summary>
        /// Comprueba el rechazo de números no finitos y referencias circulares.
        /// </summary>
        [TestMethod]
        public void Json_RejectsInvalidValues()
        {

            var filter = new Filter { Value = double.NaN };
            Assert.ThrowsException<InvalidOperationException>(() => filter.ToJson());

            var values = new List<object>();
            values.Add(values);
            filter.Value = values;
            Assert.ThrowsException<InvalidOperationException>(() => filter.ToJson());

        }

        /// <summary>
        /// Comprueba el formato de los filtros de Kivu.
        /// </summary>
        [TestMethod]
        public void FilterSet_SerializesTypedValues()
        {

            var filter = new FilterSet();
            filter.Filters.Add(new Filter { FieldName = "SellerID", Operator = "=", Value = "B12345678" });
            filter.Filters.Add(new Filter { FieldName = "TotalAmount", Operator = ">=", Value = 12.30m });

            var json = filter.ToJson();

            StringAssert.Contains(json, "\"Value\":\"B12345678\"");
            StringAssert.Contains(json, "\"Value\":12.30");
            StringAssert.Contains(json, "\"Count\":-1");

        }

        /// <summary>
        /// Comprueba la petición HTTP sin realizar conexiones externas.
        /// </summary>
        [TestMethod]
        public async Task Post_UsesKivuContractWithoutMutatingInput()
        {

            var input = new JsonSerializableKivu { ServiceKey = "original" };
            var api = new Api { ServiceKey = "test-key" };

            using (var client = new HttpClient(new StubHandler()))
            {

                var result = await ApiClient.PostAsync(input,
                    "https://example.invalid/Kivu/Taxes/SPFE/Invoices/Create",
                    api, client, CancellationToken.None);

                Assert.AreEqual(true, (bool)((IDictionary<string, object>)result)["ok"]);
                Assert.AreEqual("original", input.ServiceKey);

            }

        }

        /// <summary>
        /// Comprueba que no se envían credenciales por HTTP sin cifrar.
        /// </summary>
        [TestMethod]
        public async Task Post_RejectsInsecureEndpoint()
        {

            using (var client = new HttpClient(new StubHandler()))
                await Assert.ThrowsExceptionAsync<InvalidOperationException>(() =>
                    ApiClient.PostAsync(new JsonSerializableKivu(), "http://example.invalid",
                        new Api { ServiceKey = "test-key" }, client, CancellationToken.None));

        }

        /// <summary>
        /// Comprueba que los errores HTTP se distinguen de las respuestas de negocio.
        /// </summary>
        [TestMethod]
        public async Task Post_PreservesHttpStatus()
        {

            using (var client = new HttpClient(new ErrorHandler()))
            {

                var error = await Assert.ThrowsExceptionAsync<ApiException>(() =>
                    ApiClient.PostAsync(new JsonSerializableKivu(), "https://example.invalid",
                        new Api { ServiceKey = "test-key" }, client, CancellationToken.None));

                Assert.AreEqual(HttpStatusCode.BadRequest, error.StatusCode);
                Assert.AreEqual("{\"error\":\"invalid\"}", error.Response);

            }

        }

        /// <summary>
        /// Transporte que devuelve un error HTTP.
        /// </summary>
        private class ErrorHandler : HttpMessageHandler
        {

            /// <summary>
            /// Devuelve un error simulado.
            /// </summary>
            protected override Task<HttpResponseMessage> SendAsync(
                HttpRequestMessage request, CancellationToken cancellationToken)
            {

                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.BadRequest)
                {
                    Content = new StringContent("{\"error\":\"invalid\"}")
                });

            }

        }

        /// <summary>
        /// Transporte simulado para las pruebas del contrato HTTP.
        /// </summary>
        private class StubHandler : HttpMessageHandler
        {

            /// <summary>
            /// Comprueba los campos recibidos y devuelve una respuesta JSON.
            /// </summary>
            protected override async Task<HttpResponseMessage> SendAsync(
                HttpRequestMessage request, CancellationToken cancellationToken)
            {

                Assert.AreEqual(HttpMethod.Post, request.Method);
                Assert.AreEqual("application/x-www-form-urlencoded", request.Content.Headers.ContentType.MediaType);

                var json = await request.Content.ReadAsStringAsync();
                dynamic body = new JsonParser(json).GetResult();

                Assert.AreEqual("test-key", (string)body.ServiceKey);
                Assert.IsFalse(string.IsNullOrEmpty((string)body.TransactionID));

                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent("{\"ok\":true}")
                };

            }

        }

    }

}
