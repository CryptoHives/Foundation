@echo off
REM SPDX-FileCopyrightText: 2025 The Keepers of the CryptoHives
REM SPDX-License-Identifier: MIT OR Apache-2.0

REM update-benchmark-docs.cmd - Wrapper for update-benchmark-docs.ps1
REM Records a BenchmarkDotNet run into a worktree of the benchmarks branch
REM Run this after executing benchmarks locally on a quiet machine
REM
REM Usage: scripts\update-benchmark-docs.cmd [options]
REM        scripts\update-benchmark-docs.cmd -Project Cryptography
REM Run scripts\update-benchmark-docs.cmd -? for help

powershell.exe -NoProfile -ExecutionPolicy Bypass -File "%~dp0update-benchmark-docs.ps1" %*
