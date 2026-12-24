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

using SPFE.Business.Invoice;
using SPFE.Config;
using SPFE.Net.Rest.Json.Kivu;
using SPFE.Net.Rest.Json.Parser;
using SPFE.Net.Rest.List;
using System;
using System.Dynamic;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace SPFE.Net.Rest
{

    /// <summary>
    /// Cliente del API REST de SPFE en el backend Kivu.
    /// No establece comunicaciones directas con la AEAT.
    /// </summary>
    public static class ApiClient
    {

        #region Variables Privadas Estáticas

        /// <summary>
        /// Cliente HTTP compartido. No sigue redirecciones con credenciales.
        /// </summary>
        static readonly HttpClient _Client = new HttpClient(new HttpClientHandler()
        {
            AllowAutoRedirect = false,
            UseCookies = false
        });

        #endregion

        #region Propiedades Públicas Estáticas

        /// <summary>
        /// Configuración actual del API REST.
        /// </summary>
        public static Api Api => Settings.Current?.Api ??
            throw new InvalidOperationException("No se ha configurado el API REST.");

        #endregion

        #region Métodos Internos Estáticos

        /// <summary>
        /// Realiza una petición POST con el contrato JSON de Kivu.
        /// </summary>
        /// <param name="input">Datos de entrada.</param>
        /// <param name="url">Endpoint HTTPS.</param>
        /// <param name="api">Configuración del servicio.</param>
        /// <param name="client">Cliente HTTP.</param>
        /// <param name="cancellationToken">Token de cancelación.</param>
        /// <returns>Resultado de la llamada.</returns>
        internal static async Task<ExpandoObject> PostAsync(JsonSerializableKivu input,
            string url, Api api, HttpClient client, CancellationToken cancellationToken)
        {

            if (input == null)
                throw new ArgumentNullException(nameof(input));

            var serviceKey = api?.ServiceKey;
            if (string.IsNullOrWhiteSpace(serviceKey))
                throw new InvalidOperationException("No se ha configurado la clave de acceso al API REST.");

            Uri endpoint;
            if (!Uri.TryCreate(url, UriKind.Absolute, out endpoint) ||
                endpoint.Scheme != Uri.UriSchemeHttps || !string.IsNullOrEmpty(endpoint.UserInfo))
                throw new InvalidOperationException("Debe configurarse un endpoint HTTPS válido para el API REST.");

            using (var content = new ByteArrayContent(Encoding.UTF8.GetBytes(input.ToJson(serviceKey))))
            {

                // Kivu recibe el JSON en bruto con este tipo de contenido.
                content.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue(
                    "application/x-www-form-urlencoded");

                using (var response = await client.PostAsync(endpoint, content, cancellationToken).ConfigureAwait(false))
                {

                    var json = await response.Content.ReadAsStringAsync().ConfigureAwait(false);

                    if (!response.IsSuccessStatusCode)
                        throw new ApiException(response.StatusCode, json);

                    var result = new JsonParser(json).GetResult() as ExpandoObject;

                    if (result == null)
                        throw new FormatException("El API REST no ha devuelto un objeto JSON.");

                    return result;

                }

            }

        }

        #endregion

        #region Métodos Públicos Estáticos

        /// <summary>
        /// Realiza una petición POST asíncrona.
        /// </summary>
        /// <param name="input">Datos de entrada.</param>
        /// <param name="url">Endpoint HTTPS.</param>
        /// <param name="cancellationToken">Token de cancelación.</param>
        /// <returns>Resultado de la llamada.</returns>
        public static Task<ExpandoObject> PostAsync(JsonSerializableKivu input, string url,
            CancellationToken cancellationToken = default(CancellationToken))
        {

            return PostAsync(input, url, Api, _Client, cancellationToken);

        }

        /// <summary>
        /// Realiza una petición POST síncrona.
        /// </summary>
        /// <param name="input">Datos de entrada.</param>
        /// <param name="url">Endpoint HTTPS.</param>
        /// <returns>Resultado de la llamada.</returns>
        public static ExpandoObject Post(JsonSerializableKivu input, string url)
        {

            return PostAsync(input, url).GetAwaiter().GetResult();

        }

        /// <summary>
        /// Crea una factura mediante el API REST.
        /// </summary>
        /// <param name="invoice">Datos de la petición.</param>
        /// <returns>Resultado de la llamada.</returns>
        public static ExpandoObject Create(Invoice invoice)
        {

            return Post(invoice, Api.EndPointCreate);

        }

        /// <summary>
        /// Solicita la anulación de una factura.
        /// </summary>
        /// <param name="invoice">Datos de la petición.</param>
        /// <returns>Resultado de la llamada.</returns>
        public static ExpandoObject Delete(Invoice invoice)
        {

            return Post(invoice, Api.EndPointCancel);

        }

        /// <summary>
        /// Recupera facturas mediante los filtros de Kivu.
        /// </summary>
        /// <param name="filterSet">Datos de la petición.</param>
        /// <returns>Resultado de la llamada.</returns>
        public static ExpandoObject GetFilteredList(FilterSet filterSet)
        {

            return Post(filterSet, Api.EndPointGetFilteredList);

        }

        /// <summary>
        /// Consulta facturas por identificador.
        /// </summary>
        /// <param name="request">Datos de la petición.</param>
        /// <returns>Resultado de la llamada.</returns>
        public static ExpandoObject GetInvoices(JsonSerializableKivu request)
        {

            return Post(request, Api.EndPointGetInvoices);

        }

        /// <summary>
        /// Solicita la descarga por identificador.
        /// </summary>
        /// <param name="request">Datos de la petición.</param>
        /// <returns>Resultado de la llamada.</returns>
        public static ExpandoObject DownloadByID(JsonSerializableKivu request)
        {

            return Post(request, Api.EndPointDownloadByID);

        }

        /// <summary>
        /// Solicita la descarga por localizador.
        /// </summary>
        /// <param name="request">Datos de la petición.</param>
        /// <returns>Resultado de la llamada.</returns>
        public static ExpandoObject DownloadByLOC(JsonSerializableKivu request)
        {

            return Post(request, Api.EndPointDownloadByLOC);

        }

        /// <summary>
        /// Comunica estados del destinatario.
        /// </summary>
        /// <param name="request">Datos de la petición.</param>
        /// <returns>Resultado de la llamada.</returns>
        public static ExpandoObject CustomerEvents(JsonSerializableKivu request)
        {

            return Post(request, Api.EndPointCustomerEvents);

        }

        /// <summary>
        /// Comunica estados del emisor.
        /// </summary>
        /// <param name="request">Datos de la petición.</param>
        /// <returns>Resultado de la llamada.</returns>
        public static ExpandoObject SupplierEvents(JsonSerializableKivu request)
        {

            return Post(request, Api.EndPointSupplierEvents);

        }

        /// <summary>
        /// Solicita la validación de una factura.
        /// </summary>
        /// <param name="invoice">Datos de la petición.</param>
        /// <returns>Resultado de la llamada.</returns>
        public static ExpandoObject Validate(Invoice invoice)
        {

            return Post(invoice, Api.EndPointValidate);

        }

        #endregion

    }

}
