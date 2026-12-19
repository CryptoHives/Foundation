// SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
// SPDX-License-Identifier: MIT OR Apache-2.0

namespace CryptoHives.Foundation.Security.Certificates.X509;

/// <summary>
/// Limits the work of one validation, because received certificates can be made to cause much.
/// </summary>
internal sealed class ValidationLimits
{
    /// <summary>The number of signatures that are verified.</summary>
    public const int MaxSignatures = 100;

    /// <summary>The number of certificates that are added to a path while searching.</summary>
    public const int MaxSteps = 1000;

    /// <summary>The number of comparisons of names with name constraints, and of certificates with revocation information.</summary>
    public const int MaxComparisons = 1 << 18;

    private int _signatures = MaxSignatures;
    private int _steps = MaxSteps;
    private int _comparisons = MaxComparisons;

    /// <summary>Gets a value indicating whether a limit was exceeded.</summary>
    public bool IsExceeded { get; private set; }

    /// <summary>Counts a signature, and returns <c>false</c> if the limit is exceeded.</summary>
    public bool TryUseSignature() => TryUse(ref _signatures);

    /// <summary>Counts a step of the search, and returns <c>false</c> if the limit is exceeded.</summary>
    public bool TryUseStep() => TryUse(ref _steps);

    /// <summary>Counts a comparison, and returns <c>false</c> if the limit is exceeded.</summary>
    public bool TryUseComparison() => TryUse(ref _comparisons);

    private bool TryUse(ref int remaining)
    {
        if (remaining == 0)
        {
            IsExceeded = true;
            return false;
        }

        remaining--;
        return true;
    }
}
