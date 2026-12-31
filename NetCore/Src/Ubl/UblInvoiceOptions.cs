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

using SPFE.Business.Invoice;

namespace SPFE.Ubl
{

    /// <summary>
    /// Datos adicionales para serializar una factura en el perfil UBL SPFE, independientes del contrato JSON de Kivu.
    /// </summary>
    public sealed class UblInvoiceOptions
    {
        #region Propiedades Públicas de Instancia

        /// <summary>
        /// Domicilio del emisor. La identidad fiscal y razón social se toman de la factura; los datos duplicados deben coincidir.
        /// </summary>
        public Party Seller { get; set; }

        /// <summary>
        /// Domicilio del destinatario. Este perfil inicial requiere país ES.
        /// </summary>
        public Party Buyer { get; set; }

        /// <summary>
        /// Indica si el documento se remite como copia fiel; false representa una factura original.
        /// </summary>
        public bool IsCopy { get; set; }

        /// <summary>
        /// Medio de pago UN/ECE 4461: 10 efectivo, 30 transferencia o 1 no definido (rechazado por la AEAT en PRE con SPFE-LIST-02). Obligatorio, sin valor inicial.
        /// </summary>
        public string PaymentMeansCode { get; set; }

        /// <summary>
        /// Cuenta IBAN del beneficiario; obligatoria para el medio de pago 30 y no admitida con los demás medios.
        /// </summary>
        public string Iban { get; set; }

        /// <summary>
        /// Descripción opcional de las condiciones de pago.
        /// </summary>
        public string PaymentNote { get; set; }

        #endregion

    }
}
