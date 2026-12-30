@echo off
REM SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
REM SPDX-License-Identifier: MIT OR Apache-2.0

REM run-benchmarks.cmd - Wrapper for run-benchmarks.ps1, needs PowerShell 7
REM Usage: scripts\run-benchmarks.cmd [options]
REM Run scripts\run-benchmarks.cmd -? for help
REM
REM Examples:
REM   scripts\run-benchmarks.cmd                                     - Show the supported parameters
REM   scripts\run-benchmarks.cmd -Project Threading                  - Run Threading benchmarks
REM   scripts\run-benchmarks.cmd -Project Cryptography               - Run Cryptography benchmarks
REM   scripts\run-benchmarks.cmd -Project Cryptography -Family SHA2  - Run SHA-2 family benchmarks
REM   scripts\run-benchmarks.cmd -Project Cryptography -Family BLAKE - Run all BLAKE benchmarks
REM   scripts\run-benchmarks.cmd -Project Threading -Filter "*AsyncLock*" - Run specific benchmarks
REM   scripts\run-benchmarks.cmd -Project Cryptography -List         - List available Cryptography benchmarks

pwsh.exe -NoProfile -ExecutionPolicy Bypass -File "%~dp0run-benchmarks.ps1" %*
