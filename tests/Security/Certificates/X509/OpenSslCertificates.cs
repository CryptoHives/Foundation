// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace Cryptography.Tests.Asymmetric.X509;

using CryptoHives.Foundation.Security.Certificates.X509;
using NUnit.Framework;
using System.Collections.Generic;

/// <summary>
/// Self-signed certificates from <c>openssl req -x509</c> (OpenSSL 3.5), which does not write PSS with SHA-3.
/// </summary>
internal static class OpenSslCertificates
{
    /// <summary>Gets each certificate with its signature algorithm, hash and key algorithm.</summary>
    public static IEnumerable<TestCaseData> All()
    {
        yield return new TestCaseData(
            """
            -----BEGIN CERTIFICATE-----
            MIIDDTCCAfWgAwIBAgIUXbsy3ZBvncqVrZfU8k1pladKT4EwDQYJKoZIhvcNAQEO
            BQAwFTETMBEGA1UEAwwKcnNhLXNoYTIyNDAgFw0yNzAxMDEwODU5NTlaGA8yMTI2
            MTIwODA4NTk1OVowFTETMBEGA1UEAwwKcnNhLXNoYTIyNDCCASIwDQYJKoZIhvcN
            AQEBBQADggEPADCCAQoCggEBALQzFfNwdoJv5hCWy2qGSAujpJzpJNQv5kMGg1XH
            nVoeSYy2pJKtoq/fFZ6hx1SlTtvWXkKqj/lEiuSXxD9LYa4L/UPStr8voYyGbwYT
            VxG6IYHHFQqmrxq0NuM1U47/OmYPHx1uOvSXONdEBlfCHMYg56Qzy47QAeahjL2h
            evYDw7jZsacZzdw8b0enzW1GbL2puJbUk3Y2CCLCL8M3fP/gM38ALmpvqS5LOv/t
            zNwKMzu8s0AxtNNhToTizPebZXDZzTcDzCErLkGxXKeZaaPz3kzC02HL1wMoSLu3
            DkUXHeUy96eXARBKxkSIOXaVhyF++9u9WqMMGCOZk3cGkIMCAwEAAaNTMFEwHQYD
            VR0OBBYEFGI2IkQJKS0EIABDf7TpwMJDvxAmMB8GA1UdIwQYMBaAFGI2IkQJKS0E
            IABDf7TpwMJDvxAmMA8GA1UdEwEB/wQFMAMBAf8wDQYJKoZIhvcNAQEOBQADggEB
            AGcM+qyAL8Q9jb2dOcIihYx8jXL3wRgwp+scSyGZ3bvMbNni/QLrbiBVTj1SzrB8
            NVsl+feA16P9TvbaQHJPgfiE5Dfa8j2kNFmySLCKLLqtqUHmva79rECPt2qHoIJw
            RAYlg8nQqyJ31dPQZE4x/pDyf9pNPjVGQRDiQ++1FGoVmJaeMF/ienrvoO/vrfIl
            C1EVyoJBXS1Gyb4NLWx9MpqR01v0Wit5+V0nM9YUJLEPjkkdYdrM2gDOYtJT8DAB
            4Nu9CHo93jbhG4czCMPU/5gZboTWpaInKrfybFpvDT/poNLC9H0qOl+Q5jPOIBMq
            aFT50k6Pbu+wRdg104J3aSg=
            -----END CERTIFICATE-----
            """,
            "1.2.840.113549.1.1.14", "SHA224", CertificateKeyAlgorithm.Rsa).SetArgDisplayNames("rsa-sha224");
        yield return new TestCaseData(
            """
            -----BEGIN CERTIFICATE-----
            MIIDETCCAfmgAwIBAgIUdb1irlsFzbERI3IR8V0ZFrt9FhwwDQYJYIZIAWUDBAMO
            BQAwFzEVMBMGA1UEAwwMcnNhLXNoYTMtMjU2MCAXDTI3MDEwMTA4NTk1OVoYDzIx
            MjYxMjA4MDg1OTU5WjAXMRUwEwYDVQQDDAxyc2Etc2hhMy0yNTYwggEiMA0GCSqG
            SIb3DQEBAQUAA4IBDwAwggEKAoIBAQC0MxXzcHaCb+YQlstqhkgLo6Sc6STUL+ZD
            BoNVx51aHkmMtqSSraKv3xWeocdUpU7b1l5Cqo/5RIrkl8Q/S2GuC/1D0ra/L6GM
            hm8GE1cRuiGBxxUKpq8atDbjNVOO/zpmDx8dbjr0lzjXRAZXwhzGIOekM8uO0AHm
            oYy9oXr2A8O42bGnGc3cPG9Hp81tRmy9qbiW1JN2Nggiwi/DN3z/4DN/AC5qb6ku
            Szr/7czcCjM7vLNAMbTTYU6E4sz3m2Vw2c03A8whKy5BsVynmWmj895MwtNhy9cD
            KEi7tw5FFx3lMvenlwEQSsZEiDl2lYchfvvbvVqjDBgjmZN3BpCDAgMBAAGjUzBR
            MB0GA1UdDgQWBBRiNiJECSktBCAAQ3+06cDCQ78QJjAfBgNVHSMEGDAWgBRiNiJE
            CSktBCAAQ3+06cDCQ78QJjAPBgNVHRMBAf8EBTADAQH/MA0GCWCGSAFlAwQDDgUA
            A4IBAQCcT/YhoBp4O/4fTdJE6b63MEE73VLKn5bsHD//EC+F6IbKyQkPBfziUhbX
            LeZCJPJvcrRMxAo5FqVbR8ifIXISVMTMZegBFU6BKVrllpXCkltn36eWMY1JHmSR
            +E1guquaSO6sV6ydfQ0A2+sWGNjta9XMRaLWSjV828hlddyENt9w2PDrSHmLe/jH
            kb5/0fEhnyC9bY8KxmDZvrKTDYYWH9p0JVFtja9jmQjPwpsTR1M1UTxOZE8gIMYg
            JcYWxFDvdHXimv3pwMPd7e6o2GuatWggsDk34dxV3s3SuF9Nf4CBbNfFpCy7FWkA
            u3VEKLPayoNELc65irh3WRwwt2Cy
            -----END CERTIFICATE-----
            """,
            "2.16.840.1.101.3.4.3.14", "SHA3-256", CertificateKeyAlgorithm.Rsa).SetArgDisplayNames("rsa-sha3-256");
        yield return new TestCaseData(
            """
            -----BEGIN CERTIFICATE-----
            MIIDETCCAfmgAwIBAgIUeDnzC3bBbdLZu5A8Qu/4X+ULK6owDQYJYIZIAWUDBAMP
            BQAwFzEVMBMGA1UEAwwMcnNhLXNoYTMtMzg0MCAXDTI3MDEwMTA4NTk1OVoYDzIx
            MjYxMjA4MDg1OTU5WjAXMRUwEwYDVQQDDAxyc2Etc2hhMy0zODQwggEiMA0GCSqG
            SIb3DQEBAQUAA4IBDwAwggEKAoIBAQC0MxXzcHaCb+YQlstqhkgLo6Sc6STUL+ZD
            BoNVx51aHkmMtqSSraKv3xWeocdUpU7b1l5Cqo/5RIrkl8Q/S2GuC/1D0ra/L6GM
            hm8GE1cRuiGBxxUKpq8atDbjNVOO/zpmDx8dbjr0lzjXRAZXwhzGIOekM8uO0AHm
            oYy9oXr2A8O42bGnGc3cPG9Hp81tRmy9qbiW1JN2Nggiwi/DN3z/4DN/AC5qb6ku
            Szr/7czcCjM7vLNAMbTTYU6E4sz3m2Vw2c03A8whKy5BsVynmWmj895MwtNhy9cD
            KEi7tw5FFx3lMvenlwEQSsZEiDl2lYchfvvbvVqjDBgjmZN3BpCDAgMBAAGjUzBR
            MB0GA1UdDgQWBBRiNiJECSktBCAAQ3+06cDCQ78QJjAfBgNVHSMEGDAWgBRiNiJE
            CSktBCAAQ3+06cDCQ78QJjAPBgNVHRMBAf8EBTADAQH/MA0GCWCGSAFlAwQDDwUA
            A4IBAQAcfBfTcjkOjUv5KhqSZ1U2hmRzAM+jULnEVNWRqIZskquISlJNMVTPFcZh
            k9nr8S/FPakBRcqUlmIxf9yd48XYvP0czl+RqUMP3YNoi0GHwnRbt8LP9qMfz6h/
            LG+IyP6OFaFD4jZDuerq85zpZVaU+bLMRFXpoJWhP58dpsiZiGQgrVRVXrLKg+Gv
            /Ofrvo4DCmnWodbQcqMeMTETmqR9v66QbsydXkSRFxo5aZtIFhmFnS8ZyEn1azhr
            JyBRpZb/ICOL7+/k565BJs+futgMpc3hjrqNbPDQjFOW95Rhag9DxEddfWtMzhxi
            DRhp6jRBeMq+ei24h8dHkaJh42ql
            -----END CERTIFICATE-----
            """,
            "2.16.840.1.101.3.4.3.15", "SHA3-384", CertificateKeyAlgorithm.Rsa).SetArgDisplayNames("rsa-sha3-384");
        yield return new TestCaseData(
            """
            -----BEGIN CERTIFICATE-----
            MIIDETCCAfmgAwIBAgIUQxP6KPwyS+E6jmC/tfHNcUIn+IowDQYJYIZIAWUDBAMQ
            BQAwFzEVMBMGA1UEAwwMcnNhLXNoYTMtNTEyMCAXDTI3MDEwMTA5MDAwMFoYDzIx
            MjYxMjA4MDkwMDAwWjAXMRUwEwYDVQQDDAxyc2Etc2hhMy01MTIwggEiMA0GCSqG
            SIb3DQEBAQUAA4IBDwAwggEKAoIBAQC0MxXzcHaCb+YQlstqhkgLo6Sc6STUL+ZD
            BoNVx51aHkmMtqSSraKv3xWeocdUpU7b1l5Cqo/5RIrkl8Q/S2GuC/1D0ra/L6GM
            hm8GE1cRuiGBxxUKpq8atDbjNVOO/zpmDx8dbjr0lzjXRAZXwhzGIOekM8uO0AHm
            oYy9oXr2A8O42bGnGc3cPG9Hp81tRmy9qbiW1JN2Nggiwi/DN3z/4DN/AC5qb6ku
            Szr/7czcCjM7vLNAMbTTYU6E4sz3m2Vw2c03A8whKy5BsVynmWmj895MwtNhy9cD
            KEi7tw5FFx3lMvenlwEQSsZEiDl2lYchfvvbvVqjDBgjmZN3BpCDAgMBAAGjUzBR
            MB0GA1UdDgQWBBRiNiJECSktBCAAQ3+06cDCQ78QJjAfBgNVHSMEGDAWgBRiNiJE
            CSktBCAAQ3+06cDCQ78QJjAPBgNVHRMBAf8EBTADAQH/MA0GCWCGSAFlAwQDEAUA
            A4IBAQB53si+qbD1wK3tb0Tw8rY7i661WPyxowssxgXAdUr/QuhpRfquCWNleo9F
            wFs8mO9is985KSPBJw4ALOCXMs0y/mKNQUihhDWpA00+A4K8w6XN6kRmRm0/Nw8v
            lB0O75ubWpsq2Flhz0E0Pe2yuL2AT8jvviE/ojD2DiWq9JhiyhfN/SQxETXmvqDN
            Tbi44A4LiolqLiXlJknEOyNgHQ6c9uwBwcRrP6JJAuoBYsDcK6VxbCsd1BjntqKN
            vZsnmcBwIoHN8Q9EmEU5DCwT/qRUXBBSKkLsaaBZvDylx8CyNa+UcPx2SqsNlQlB
            8CrcNl36/y9CapeLMX67JcPYJ1bp
            -----END CERTIFICATE-----
            """,
            "2.16.840.1.101.3.4.3.16", "SHA3-512", CertificateKeyAlgorithm.Rsa).SetArgDisplayNames("rsa-sha3-512");
        yield return new TestCaseData(
            """
            -----BEGIN CERTIFICATE-----
            MIIBfzCCASWgAwIBAgIUaWoEi34ZrmIG3LMXLdz59tR0wD4wCgYIKoZIzj0EAwEw
            FDESMBAGA1UEAwwJZWMtc2hhMjI0MCAXDTI3MDEwMTA4NTk1OVoYDzIxMjYxMjA4
            MDg1OTU5WjAUMRIwEAYDVQQDDAllYy1zaGEyMjQwWTATBgcqhkjOPQIBBggqhkjO
            PQMBBwNCAATkA7QIdDFfiYGa2reSwvCK4MVJZ6F5/XJHPPIhD4YlFuD6gUIdQbez
            VINUGGPpTv+bZBGzYc49Y6FjFb96WlUfo1MwUTAdBgNVHQ4EFgQU1Wgu2+G7/qsL
            PmQ/i4AVYPH+KJwwHwYDVR0jBBgwFoAU1Wgu2+G7/qsLPmQ/i4AVYPH+KJwwDwYD
            VR0TAQH/BAUwAwEB/zAKBggqhkjOPQQDAQNIADBFAiEA5Kz0AR4aWEcIevLXWJjn
            11jmVEKqkFOCLiLg3g+ZQwsCIAuvWPZG2UddRSdHds1koRlMKV8cGIKQuACgGpJy
            gbBI
            -----END CERTIFICATE-----
            """,
            "1.2.840.10045.4.3.1", "SHA224", CertificateKeyAlgorithm.ECDsa).SetArgDisplayNames("ec-sha224");
        yield return new TestCaseData(
            """
            -----BEGIN CERTIFICATE-----
            MIIBhTCCASqgAwIBAgIUSkvtJqyvwg+Wpm3MrXAQPVGrGcwwCwYJYIZIAWUDBAMK
            MBYxFDASBgNVBAMMC2VjLXNoYTMtMjU2MCAXDTI3MDEwMTA4NTk1OVoYDzIxMjYx
            MjA4MDg1OTU5WjAWMRQwEgYDVQQDDAtlYy1zaGEzLTI1NjBZMBMGByqGSM49AgEG
            CCqGSM49AwEHA0IABOQDtAh0MV+JgZrat5LC8IrgxUlnoXn9ckc88iEPhiUW4PqB
            Qh1Bt7NUg1QYY+lO/5tkEbNhzj1joWMVv3paVR+jUzBRMB0GA1UdDgQWBBTVaC7b
            4bv+qws+ZD+LgBVg8f4onDAfBgNVHSMEGDAWgBTVaC7b4bv+qws+ZD+LgBVg8f4o
            nDAPBgNVHRMBAf8EBTADAQH/MAsGCWCGSAFlAwQDCgNIADBFAiEA+kB6KIiJ3BVI
            YUMZz6PwYih4t00gunTl2K2AUKBroX8CID/5zpEyGfEPcXI6V3ghD1lgsEnWPdJ6
            gUrcpHjBplD5
            -----END CERTIFICATE-----
            """,
            "2.16.840.1.101.3.4.3.10", "SHA3-256", CertificateKeyAlgorithm.ECDsa).SetArgDisplayNames("ec-sha3-256");
        yield return new TestCaseData(
            """
            -----BEGIN CERTIFICATE-----
            MIIBhTCCASqgAwIBAgIUAf/g9d0sEg9l6X0nKi6YwKMrwNkwCwYJYIZIAWUDBAML
            MBYxFDASBgNVBAMMC2VjLXNoYTMtMzg0MCAXDTI3MDEwMTA4NTk1OVoYDzIxMjYx
            MjA4MDg1OTU5WjAWMRQwEgYDVQQDDAtlYy1zaGEzLTM4NDBZMBMGByqGSM49AgEG
            CCqGSM49AwEHA0IABOQDtAh0MV+JgZrat5LC8IrgxUlnoXn9ckc88iEPhiUW4PqB
            Qh1Bt7NUg1QYY+lO/5tkEbNhzj1joWMVv3paVR+jUzBRMB0GA1UdDgQWBBTVaC7b
            4bv+qws+ZD+LgBVg8f4onDAfBgNVHSMEGDAWgBTVaC7b4bv+qws+ZD+LgBVg8f4o
            nDAPBgNVHRMBAf8EBTADAQH/MAsGCWCGSAFlAwQDCwNIADBFAiBQqWc11hCjeUQN
            S+q1iq2zdeaxWGDDLqhw8vYJ7e/RHQIhAOYkSU6UFlmGuvwV9QMvCS8zoSiunRpe
            eCZVRzf77iOf
            -----END CERTIFICATE-----
            """,
            "2.16.840.1.101.3.4.3.11", "SHA3-384", CertificateKeyAlgorithm.ECDsa).SetArgDisplayNames("ec-sha3-384");
        yield return new TestCaseData(
            """
            -----BEGIN CERTIFICATE-----
            MIIBhTCCASqgAwIBAgIUTLgc0Q4chQ/teJSgjULyo2BuAlIwCwYJYIZIAWUDBAMM
            MBYxFDASBgNVBAMMC2VjLXNoYTMtNTEyMCAXDTI3MDEwMTA5MDAwMFoYDzIxMjYx
            MjA4MDkwMDAwWjAWMRQwEgYDVQQDDAtlYy1zaGEzLTUxMjBZMBMGByqGSM49AgEG
            CCqGSM49AwEHA0IABOQDtAh0MV+JgZrat5LC8IrgxUlnoXn9ckc88iEPhiUW4PqB
            Qh1Bt7NUg1QYY+lO/5tkEbNhzj1joWMVv3paVR+jUzBRMB0GA1UdDgQWBBTVaC7b
            4bv+qws+ZD+LgBVg8f4onDAfBgNVHSMEGDAWgBTVaC7b4bv+qws+ZD+LgBVg8f4o
            nDAPBgNVHRMBAf8EBTADAQH/MAsGCWCGSAFlAwQDDANIADBFAiBWykzTHcwwvuOD
            QrnCw770qzvfOk6ujrqsDTIQJOv/RAIhAP4P6AR13yiY4dzv4l45INTklPjYkzv2
            tydHAMI4LOhO
            -----END CERTIFICATE-----
            """,
            "2.16.840.1.101.3.4.3.12", "SHA3-512", CertificateKeyAlgorithm.ECDsa).SetArgDisplayNames("ec-sha3-512");
        yield return new TestCaseData(
            """
            -----BEGIN CERTIFICATE-----
            MIIDdTCCAimgAwIBAgIUYio3n0bsfuMp69bakE1cn5YiJg4wQQYJKoZIhvcNAQEK
            MDSgDzANBglghkgBZQMEAgQFAKEcMBoGCSqGSIb3DQEBCDANBglghkgBZQMEAgQF
            AKIDAgEcMBUxEzARBgNVBAMMCnBzcy1zaGEyMjQwIBcNMjcwMTAxMDg1OTU5WhgP
            MjEyNjEyMDgwODU5NTlaMBUxEzARBgNVBAMMCnBzcy1zaGEyMjQwggEiMA0GCSqG
            SIb3DQEBAQUAA4IBDwAwggEKAoIBAQC0MxXzcHaCb+YQlstqhkgLo6Sc6STUL+ZD
            BoNVx51aHkmMtqSSraKv3xWeocdUpU7b1l5Cqo/5RIrkl8Q/S2GuC/1D0ra/L6GM
            hm8GE1cRuiGBxxUKpq8atDbjNVOO/zpmDx8dbjr0lzjXRAZXwhzGIOekM8uO0AHm
            oYy9oXr2A8O42bGnGc3cPG9Hp81tRmy9qbiW1JN2Nggiwi/DN3z/4DN/AC5qb6ku
            Szr/7czcCjM7vLNAMbTTYU6E4sz3m2Vw2c03A8whKy5BsVynmWmj895MwtNhy9cD
            KEi7tw5FFx3lMvenlwEQSsZEiDl2lYchfvvbvVqjDBgjmZN3BpCDAgMBAAGjUzBR
            MB0GA1UdDgQWBBRiNiJECSktBCAAQ3+06cDCQ78QJjAfBgNVHSMEGDAWgBRiNiJE
            CSktBCAAQ3+06cDCQ78QJjAPBgNVHRMBAf8EBTADAQH/MEEGCSqGSIb3DQEBCjA0
            oA8wDQYJYIZIAWUDBAIEBQChHDAaBgkqhkiG9w0BAQgwDQYJYIZIAWUDBAIEBQCi
            AwIBHAOCAQEAgfKHdhpVQosrQeSkPwwBPZ4QkLXaswvSEK9TT70oK+bbIT2wbyYV
            Fld/pwQFH+7B0XCsRKu+DaIh3sdmH/cpVHbV288S1UA9PV9U2uJEHv8XvHwyW8+b
            TuZdV97dESH3QKjTVWhirGpqtru904xqY4NGyq8SQ/Vm6ibbzcQLuWEzC5CYjulf
            MvavXgWcdi/bop/OyIOI23hvL8QRRrVwaLCleK/wdEhMrwfW8thzdnIWsH25hQ6b
            K7UjfQyb9FQSsOXk6OvURcV7RzfXoXQedr5Xs2AXJxBoMP2vHXhrHoFHG2cy2y8t
            gx5BISrKU5BYy/bAvgzoNhvgPH08eAKVgw==
            -----END CERTIFICATE-----
            """,
            "1.2.840.113549.1.1.10", "SHA224", CertificateKeyAlgorithm.Rsa).SetArgDisplayNames("pss-sha224");
        yield return new TestCaseData(
            """
            -----BEGIN CERTIFICATE-----
            MIIDazCCAh+gAwIBAgIUWEzqlEgFfnMAz866OOJNwB7fwGMwQQYJKoZIhvcNAQEK
            MDSgDzANBglghkgBZQMEAgEFAKEcMBoGCSqGSIb3DQEBCDANBglghkgBZQMEAgEF
            AKIDAgEgMBExDzANBgNVBAMMBnBzc2tleTAgFw0yNzAxMDEwOTAwMDBaGA8yMTI2
            MTIwODA5MDAwMFowETEPMA0GA1UEAwwGcHNza2V5MIIBIDALBgkqhkiG9w0BAQoD
            ggEPADCCAQoCggEBALPJa78MxU0aLzCFo613ObpnG1SmWG5mNJO9iV+MkqvncPli
            IuR4XYLqrNgMeqq68rcBpI9lM+83RGl5PnWpzq4jiAXOy7oWoCkzhedbZOQkJPFU
            xTyWi9Asyfcifwy8whd9IqR6N81Fea8c7Hh25XGlTFSbWIPqgH4AidIhas4GLyLT
            ncHZw7IdAOjLi16l+A9j1IWT+rdp6HPRGb+DVJUfn6X3xwhPqLYYKgjlRr/uRJN2
            dyQUEm2VXGk8b9RVEPiZN1/xyBDT+y8hH1AtCveW3NOYlieEDPSS7oLC2uJmmBM2
            PBTWdTjhUI9L6nX79xCPwJh/j12NqUkXdN0LhmECAwEAAaNTMFEwHQYDVR0OBBYE
            FM4G5hy2JeJicgeUu3w7fqi0oA1zMB8GA1UdIwQYMBaAFM4G5hy2JeJicgeUu3w7
            fqi0oA1zMA8GA1UdEwEB/wQFMAMBAf8wQQYJKoZIhvcNAQEKMDSgDzANBglghkgB
            ZQMEAgEFAKEcMBoGCSqGSIb3DQEBCDANBglghkgBZQMEAgEFAKIDAgEgA4IBAQAl
            Qsp4C3Wlgzi09tHeG4Q+Y3HMh91f9STUh7Qx5b5bDIc8UjhUzF3CDk4/mEe0+8iE
            Qe8pRRT3stfmxJnEMqcrZwuMld6P6kq44Kj1Dff1gPeP/GrBnBCbc33QsvOxJ4f5
            ZLQdX6suj3a0F8cnuVyf5GmRYJNs/QrnMOeCXIklXSq+RU8ZekfYcq9q10fcxYzR
            oSUQl14wQ96slEvHLzpv3wWiOI7OZuEkTaGYjSd3GLifpzYHmDmGfx7IddrlyxNc
            j5BWgGlOKF/Yq/X/cgatLy40HrDJ2GbW6HzLF3sMMj4rzfjMPm6BoBjbsH1/CzOc
            2VwBmAyXA3f6Sv63pGXe
            -----END CERTIFICATE-----
            """,
            "1.2.840.113549.1.1.10", "SHA256", CertificateKeyAlgorithm.RsaPss).SetArgDisplayNames("psskey");
        yield return new TestCaseData(
            """
            -----BEGIN CERTIFICATE-----
            MIIDpzCCAlugAwIBAgIUS3SAVWlzpTh53z8j3XZT1wIVJz8wQQYJKoZIhvcNAQEK
            MDSgDzANBglghkgBZQMEAgEFAKEcMBoGCSqGSIb3DQEBCDANBglghkgBZQMEAgEF
            AKIDAgEgMBQxEjAQBgNVBAMMCXBzc2tleTI1NjAgFw0yNzAxMDEwOTAwMDBaGA8y
            MTI2MTIwODA5MDAwMFowFDESMBAGA1UEAwwJcHNza2V5MjU2MIIBVjBBBgkqhkiG
            9w0BAQowNKAPMA0GCWCGSAFlAwQCAQUAoRwwGgYJKoZIhvcNAQEIMA0GCWCGSAFl
            AwQCAQUAogMCASADggEPADCCAQoCggEBALzZTVc8oxv1T1qlaS/COAdBNXAN1q2t
            ljEI8Wg352mEa5kWd7sIWGMgqKugj/g85v0JQ6HbxWc7NYbsOU6RNZmDHBX2UQt/
            25gFIA50LA84gP57cyPzXr2VLiahwX15anUXtUZ2Xe2QcIyXqPlaibJNU9zjue70
            J/8nnpTekB9D6s3srYiPDkgcpxO4IBod0GhSzksYuIow3ZHFDlZbcbF0OQeKSYmT
            C5+z+n6dFTql2Ss3dXCWF+2Pcxpgg/w6eQxoiUEbdmlWK8avoEvhPE43BJmLAovn
            wFKmh51Br6nfnudL28Dn0nSGBkBOmIp2LIew+8fW1S1xWRZBLfv5YM0CAwEAAaNT
            MFEwHQYDVR0OBBYEFCseISHIf6Vj3gKD6nJ2cD46iKDuMB8GA1UdIwQYMBaAFCse
            ISHIf6Vj3gKD6nJ2cD46iKDuMA8GA1UdEwEB/wQFMAMBAf8wQQYJKoZIhvcNAQEK
            MDSgDzANBglghkgBZQMEAgEFAKEcMBoGCSqGSIb3DQEBCDANBglghkgBZQMEAgEF
            AKIDAgEgA4IBAQChhcYuFWJf9nSda5OJp5gCRy0dW1OyZZ/MWjqmvNBPGqWMens/
            E9mVFhmMS7lGDjaLTrIMjFwTGZvCirfL6MURqW7LhUucAKkSpbuKs3v2p3NUlyQg
            BnppQYZg18ibthAc6M7FS4mo9UGzyFY7ClYJs8IZrgojIDU3tdUB1BBfvqKPM7eH
            xzzNhx/LnYWyPNZps0NzyDxaLawpfxjJaDbpT73NYj88P0F5losKQWE2DXuwKywf
            eCdciMszFQRCFVHw0UFJhW+tt97vtyngztPZI21KXq0EdV5GDsEzjziGt5UnSyCo
            UOLUI6go6WCn0wwHoIEAStnPIo8md8PBd6QA
            -----END CERTIFICATE-----
            """,
            "1.2.840.113549.1.1.10", "SHA256", CertificateKeyAlgorithm.RsaPss).SetArgDisplayNames("psskey256");
    }
}
