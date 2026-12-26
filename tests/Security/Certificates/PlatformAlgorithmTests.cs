// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

#pragma warning disable IL2026, IL2075 // The tests are never trimmed

namespace Cryptography.Tests.Asymmetric;

using CryptoHives.Foundation.Security.Certificates.X509;
using CryptoHives.Foundation.Security.Cryptography.Asymmetric;
using NUnit.Framework;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using Sys = System.Security.Cryptography;

/// <summary>
/// Checks in the compiled code that generating an RSA key is the only use of a platform algorithm.
/// </summary>
[TestFixture]
[Parallelizable(ParallelScope.All)]
public class PlatformAlgorithmTests
{
    private const BindingFlags AllDeclared =
        BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly;

    private static readonly Dictionary<short, OpCode> _opCodes = typeof(OpCodes)
        .GetFields(BindingFlags.Public | BindingFlags.Static)
        .Select(f => (OpCode)f.GetValue(null)!)
        .ToDictionary(o => o.Value);

    // Names, parameters and errors, which do no cryptography.
    private static readonly HashSet<Type> _allowedTypes =
    [
        typeof(Sys.CryptographicException),
        typeof(Sys.HashAlgorithmName),
        typeof(Sys.KeySizes),
        typeof(Sys.Oid),
        typeof(Sys.OidCollection),
        typeof(Sys.RSASignaturePadding),
        typeof(Sys.RSAEncryptionPadding),
#if !NET462
        typeof(Sys.ECCurve),
        typeof(Sys.ECCurve.NamedCurves),
#endif
    ];

    [Test]
    public void OnlyRsaKeyGenerationUsesPlatform()
    {
        IEnumerable<Type> types = typeof(X509Certificate).Assembly.GetTypes().Concat(
            typeof(RsaCipher).Assembly.GetTypes().Where(t =>
                t.Namespace?.StartsWith("CryptoHives.Foundation.Security.Cryptography.Asymmetric", StringComparison.Ordinal) == true));

        var violations = new List<string>();
        bool rsaCreateFound = false;
        foreach (Type type in types)
        {
            IEnumerable<MethodBase> methods = type.GetMethods(AllDeclared).Cast<MethodBase>().Concat(type.GetConstructors(AllDeclared));
            foreach (MethodBase method in methods)
            {
                foreach (MethodBase target in GetReferencedMethods(method))
                {
                    if (!IsPlatformEntryPoint(target)) continue;

                    if (target.DeclaringType == typeof(Sys.RSA) && target.Name == nameof(Sys.RSA.Create))
                    {
                        rsaCreateFound = true;
                        continue;
                    }

                    violations.Add($"{type.FullName}.{method.Name} uses {target.DeclaringType}.{target.Name}");
                }
            }
        }

#if NETFRAMEWORK || LIB_NETSTANDARD
        Assert.That(rsaCreateFound, Is.False, "RsaManaged is not part of this target.");
#else
        Assert.That(rsaCreateFound, Is.True, "The scan must find the known use.");
#endif
        Assert.That(violations, Is.Empty);
    }

    // A platform algorithm starts with a static method or the constructor of a concrete type.
    private static bool IsPlatformEntryPoint(MethodBase method)
    {
        Type? type = method.DeclaringType;
        return type?.Namespace?.StartsWith("System.Security.Cryptography", StringComparison.Ordinal) == true
            && type.Assembly != typeof(RsaCipher).Assembly
            && (method.IsStatic || (method.IsConstructor && !type.IsAbstract))
            && !_allowedTypes.Contains(type);
    }

    private static IEnumerable<MethodBase> GetReferencedMethods(MethodBase method)
    {
        byte[]? il = method.GetMethodBody()?.GetILAsByteArray();
        if (il is null) yield break;

        Type[]? typeArguments = method.DeclaringType!.IsGenericType ? method.DeclaringType.GetGenericArguments() : null;
        Type[]? methodArguments = method.IsGenericMethod ? method.GetGenericArguments() : null;

        int offset = 0;
        while (offset < il.Length)
        {
            short value = il[offset++];
            if (value == 0xFE) value = unchecked((short)(0xFE00 | il[offset++]));

            OperandType operand = _opCodes[value].OperandType;
            if (operand is OperandType.InlineMethod or OperandType.InlineTok)
            {
                MemberInfo? member = method.Module.ResolveMember(BitConverter.ToInt32(il, offset), typeArguments, methodArguments);
                if (member is MethodBase target) yield return target;
            }

            offset += operand switch {
                OperandType.InlineNone => 0,
                OperandType.ShortInlineBrTarget or OperandType.ShortInlineI or OperandType.ShortInlineVar => 1,
                OperandType.InlineVar => 2,
                OperandType.InlineI8 or OperandType.InlineR => 8,
                OperandType.InlineSwitch => 4 + (4 * BitConverter.ToInt32(il, offset)),
                _ => 4
            };
        }
    }
}
