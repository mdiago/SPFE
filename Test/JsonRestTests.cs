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
