# Prueba UBL, firma y envío a preproducción

Este ejecutable crea una factura ordinaria UBL 2.5, la firma con un certificado del almacén personal de Windows y, cuando se solicita, la valida o remite al entorno PRE de la AEAT. Una prueba local o una respuesta HTTP 200 no acreditan la aceptación por la AEAT: debe revisarse `Accepted`, el código de negocio y cada resultado de factura.

## Perfil implementado

Factura `380`, EUR, emisor y destinatario en España, cantidades positivas, precios no negativos e IVA general positivo agrupado por tipo. Los importes se expresan con cultura invariable y se redondean a dos decimales con `MidpointRounding.AwayFromZero`. El total de cada categoría se calcula sobre la suma de sus bases. El domicilio requiere dirección, municipio, código postal, provincia y país ES.

No se admiten descuentos explícitos, rectificativas, retenciones, recargo de equivalencia, exenciones, inversión del sujeto pasivo, impuestos distintos de IVA ni múltiples vencimientos. Los datos no compatibles provocan una excepción, en lugar de producir una factura con tratamiento fiscal incompleto. `TaxItems`, si se informa, debe coincidir con las líneas. Los domicilios se proporcionan explícitamente mediante `UblInvoiceOptions.Seller` y `Buyer`; las identidades se toman de `Invoice`.

El medio de pago es obligatorio (`PaymentMeansCode` en la configuración): `10` (efectivo) o `30` (transferencia, con `Iban` sin espacios). El serializador también admite `1` (no definido), pero la validación de preproducción lo rechazó el 31/12/2026 con el error `SPFE-LIST-02`. La AEAT realiza las validaciones fiscales, censales y de representación que no cubre el serializador.

## Firma y certificado

`CertificateStore.Find(thumbprint, StoreLocation.LocalMachine)` selecciona un certificado único y vigente con clave privada asociada. También admite `CurrentUser`. El llamante debe liberar el certificado. El usuario de Windows que ejecuta la aplicación necesita permiso para utilizar su clave privada.

Se genera XMLDSig enveloped RSA-SHA256 con canonicalización exclusiva y certificado público en `KeyInfo`, dentro de `ext:UBLExtensions/sig:UBLDocumentSignatures`. Se firma el documento completo y se verifica el resultado antes de devolverlo. No se exporta la clave privada. El código rechaza documentos ya firmados; no implementa cofirma, XAdES, sellos de tiempo ni validación de confianza/revocación. `Verify` debe recibir el certificado esperado. No se debe volver a indentar o modificar el XML después de firmarlo; utilice `UblXml.ToUtf8` para guardarlo.

La firma de documento es independiente de la autenticación mutua HTTPS. El transporte ebMS de la AEAT no requiere firma criptográfica del sobre según sus especificaciones consultadas. No se desactiva la validación del certificado del servidor.

## Configuración y ejecución

Copie `example.xml` fuera del repositorio y sustituya sus datos ficticios. El XML de configuración no es una factura UBL: se transforma en una mediante el serializador. Use un número de factura de prueba nuevo, fechas coherentes e identidades autorizadas. Para cualquier petición de red es obligatorio `LiveTest="true"`. El ejemplo de red opera en nombre propio y comprueba que el NIF del emisor aparece en el certificado seleccionado; la AEAT decide la autorización efectiva.

Desde la raíz del repositorio:

```powershell
# Sólo serializar (no requiere certificado ni acceso a red).
dotnet run --project Examples/SPFE.Preproduction -- config.xml resultados-ubl serialize

# Firmar y verificar localmente con el certificado seleccionado.
dotnet run --project Examples/SPFE.Preproduction -- config.xml resultados-firma sign HUELLA_DEL_CERTIFICADO LocalMachine

# Validar el XML firmado en preproducción.
dotnet run --project Examples/SPFE.Preproduction -- config.xml resultados-validacion validate HUELLA_DEL_CERTIFICADO LocalMachine

# Firmar, validar y enviar sólo si la validación ha sido aceptada.
dotnet run --project Examples/SPFE.Preproduction -- config.xml resultados-envio send HUELLA_DEL_CERTIFICADO LocalMachine
```

Cada ejecución exige una carpeta de salida nueva. Los resultados incluyen `invoice.ubl.xml`, `invoice.signed.xml`, comprobación de firma, respuestas originales y resúmenes de los acuses. Pueden contener datos fiscales y personales; guárdelos fuera del control de versiones.

El cliente admite una factura de hasta 5 MB por petición, lectura de respuesta de hasta 16 MB y un tiempo máximo de 90 segundos. Interpreta MIME UTF-8 con partes `binary`, `8bit`, `7bit` o Base64. Conserva todos los errores de negocio aunque varios correspondan a una única factura. Comprueba el `RefToMessageId` y la referencia a la factura; las respuestas truncadas, no correlacionadas o SOAP Fault no son aceptaciones.

El programa escribe `send-attempt.txt` antes de remitir la factura. Si se interrumpe la conexión después del POST, el resultado es incierto: consulte el estado de la factura en la AEAT antes de repetir. No cambie de número para reintentar una operación cuyo resultado desconoce. No hay reintentos automáticos. La consulta y anulación todavía no están implementadas en esta biblioteca.

Un «Acceso denegado» al abrir o utilizar la clave privada no se resuelve exportando el certificado público. Ejecute la prueba desde la sesión autorizada de Windows o solicite al administrador el permiso de uso de esa clave. No publique PFX, claves privadas ni contraseñas en el repositorio.

## Pruebas y contratos

```powershell
dotnet build SPFE.sln
dotnet test Test/SPFE.Test.csproj
```

Los tests automáticos no realizan envíos. Cubren XSD UBL 2.5, importes y codificación, firma y persistencia con certificado temporal, rechazo de DTD, construcción SOAP/MIME, correlación, errores SOAP y errores de negocio del ejemplo oficial AEAT.

Contratos consultados:

- [WSDL/XSD AEAT, entorno PRE](https://www.agenciatributaria.es/static_files/AEAT_Desarrolladores/EEDD/Facturacion-electronica/wsdl_xsd.zip).
- [Ejemplo de remisión](https://www.agenciatributaria.es/static_files/AEAT_Desarrolladores/EEDD/Facturacion-electronica/SendInvoicesSOAP.zip).
- [Ejemplo de validación](https://www.agenciatributaria.es/static_files/AEAT_Desarrolladores/EEDD/Facturacion-electronica/ejemplos/ValidationInvoiceSOAP.zip).
- [Catálogo de servicios AEAT](https://www.agenciatributaria.es/static_files/AEAT_Desarrolladores/EEDD/Facturacion-electronica/CatalogoServicios.pdf).
- [Formatos de entrada y salida](https://www.agenciatributaria.es/static_files/AEAT_Desarrolladores/EEDD/Facturacion-electronica/FormatosEntradaSalida.pdf).
- [Especificación OASIS UBL 2.5](https://docs.oasis-open.org/ubl/os-UBL-2.5/UBL-2.5.html).
