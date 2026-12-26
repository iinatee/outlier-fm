"""Runs the hook library (dobby.dll, from BepInEx/core) on every function of FM's that Outlier hooks, and looks where the moved beginning leads.

A hook writes a jump over the first bytes of a function and moves what stood there somewhere else. dobby.dll moves a conditional jump at the very
beginning to the wrong place: 4 bytes too far for a short one, 1 GB too far for a long one. FM then runs into nothing and closes, without a line in
any log. 0.39.0 hooked Panel.OnForcedActivation, which begins with one, and FM closed at its first screen (26 Dec 2026).

It needs FM's GameAssembly.dll and dobby.dll (never in this repository) and where the functions begin, from Fm Skin/tools/il2cpp-dis. Run it after an
update of FM and when a hook is added; it writes hooks.txt, which tests/test_hooks.py holds every hook in the source against.

  pip install unicorn capstone pefile
  python3 tools/hook-check/check.py --names                        the two patterns to give il2cpp-dis
  python3 tools/hook-check/check.py <GameAssembly.dll> <dobby.dll> <what il2cpp-dis printed> <FM's version>
"""
import os, re, struct, sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import hooks                                                                     # noqa: E402  which functions the source hooks

CLOSED = ('Panel', 'OnForcedActivation')                                          # what 0.39.0 hooked: always tried, and it must come out wrong
BASE, FM, LIB = 0x180000000, 0x7ff880000000, 0x7ff900000000                      # as in the listing; in the memory of this test


class Library:
    """dobby.dll in an x64 emulator, with as much of Windows as it asks for"""
    HEAP, STACK, TEB, IMPORTS = 0x21a00000000, 0x10000000, 0x20000000, 0x30000000

    def __init__(self, path):
        import pefile
        import unicorn as uc
        import unicorn.x86_const as x
        self.uc, self.x = uc, x
        pe = pefile.PE(path)
        u = self.u = uc.Uc(uc.UC_ARCH_X86, uc.UC_MODE_64)
        u.mem_map(LIB, (pe.OPTIONAL_HEADER.SizeOfImage + 0xffff) & ~0xffff)
        u.mem_write(LIB, pe.get_memory_mapped_image(ImageBase=LIB))
        for at, size in ((self.HEAP, 0x4000000), (self.STACK, 0x200000), (self.TEB, 0x10000), (self.IMPORTS, 0x10000)):
            u.mem_map(at, size)
        q = lambda a, v: u.mem_write(a, struct.pack('<Q', v))
        u.reg_write(x.UC_X86_REG_GS_BASE, self.TEB)
        q(self.TEB + 0x30, self.TEB); q(self.TEB + 0x58, self.TEB + 0x2000); q(self.TEB + 0x2000, self.TEB + 0x3000); q(self.TEB + 0x60, self.TEB + 0x4000)
        u.mem_write(self.IMPORTS, b'\xc3' * 0x10000)
        self.names, self.slots, self.free, self.slot, self.died = {}, {}, self.HEAP + 0x1000, 0, ''
        for d in pe.DIRECTORY_ENTRY_IMPORT:
            for f in d.imports:
                a = self.IMPORTS + 16 * len(self.names)
                self.names[a] = f.name.decode()
                q(f.address if f.address >= LIB else f.address - BASE + LIB, a)
        self.exports = {e.name.decode(): LIB + e.address for e in pe.DIRECTORY_ENTRY_EXPORT.symbols}
        u.hook_add(uc.UC_HOOK_CODE, self._windows, begin=self.IMPORTS, end=self.IMPORTS + 0xfeff)
        self.call(LIB + pe.OPTIONAL_HEADER.AddressOfEntryPoint, LIB, 1, 0)

    def _windows(self, u, at, size, _):
        n, x = self.names.get(at), self.x
        if n is None:
            return
        c, d, r8, r9 = (u.reg_read(r) for r in (x.UC_X86_REG_RCX, x.UC_X86_REG_RDX, x.UC_X86_REG_R8, x.UC_X86_REG_R9))
        r = 1
        if n in ('HeapAlloc', 'HeapReAlloc'):
            z = r8 if n == 'HeapAlloc' else r9
            r = self.free; self.free += (z + 31) & ~15
            if n == 'HeapReAlloc':
                u.mem_write(r, bytes(u.mem_read(r8, z)))
        elif n == 'VirtualAlloc':
            r = c or 0x21b00000000
            try: u.mem_map(r, (d + 0xffff) & ~0xffff)
            except self.uc.UcError: r = 0
        elif n == 'VirtualQuery':
            r = 0
            for a, b, _p in sorted(u.mem_regions()):
                if c <= b:
                    info = (c, 0, 0, 0, a - c, 0x10000, 1, 0, 0) if c < a else (a, a, 0x20, 0, b + 1 - a, 0x1000, 0x20, 0x1000000, 0)
                    u.mem_write(d, struct.pack('<QQIIQIIII', *info)); r = 48
                    break
        elif n == 'GetSystemInfo': u.mem_write(c, struct.pack('<HHIQQQIIIHH', 9, 0, 4096, 0x10000, 0x7ffffffeffff, 0xff, 8, 8664, 0x10000, 0, 0))
        elif n == 'VirtualProtect': u.mem_write(r9, struct.pack('<I', 0x20))
        elif n in ('FlsAlloc', 'TlsAlloc'): self.slot += 1; r = self.slot
        elif n in ('FlsGetValue', 'TlsGetValue'): r = self.slots.get(c, 0)
        elif n in ('FlsSetValue', 'TlsSetValue'): self.slots[c] = d
        elif n == 'GetStartupInfoW': u.mem_write(c, b'\0' * 104)
        elif n in ('GetCommandLineA', 'GetCommandLineW'): r = self.TEB + 0x5000
        elif n == 'EncodePointer': r = c
        elif n in ('GetACP', 'GetOEMCP'): r = 1252
        elif n == 'InitializeSListHead': u.mem_write(c, b'\0' * 16)
        elif n in ('QueryPerformanceCounter', 'GetSystemTimeAsFileTime'): u.mem_write(c, struct.pack('<Q', 12345678))
        elif n in ('TerminateProcess', 'ExitProcess', 'RaiseException', 'UnhandledExceptionFilter'): self.died = n; u.emu_stop()
        elif n in ('GetLastError', 'GetEnvironmentStringsW', 'GetModuleHandleW', 'LoadLibraryExW', 'GetProcAddress', 'IsDebuggerPresent', 'GetStdHandle', 'GetFileType',
                   'IsProcessorFeaturePresent', 'GetCPInfo', 'RtlLookupFunctionEntry', 'InterlockedFlushSList', 'GetModuleHandleExW'): r = 0
        u.reg_write(x.UC_X86_REG_RAX, r)

    def call(self, f, *args):
        u, x, end = self.u, self.x, self.IMPORTS + 0xff00
        sp = self.STACK + 0x1f0000 - 8
        u.mem_write(sp, struct.pack('<Q', end)); u.reg_write(x.UC_X86_REG_RSP, sp)
        for r, v in zip((x.UC_X86_REG_RCX, x.UC_X86_REG_RDX, x.UC_X86_REG_R8, x.UC_X86_REG_R9), args):
            u.reg_write(r, v)
        u.emu_start(f, end, count=5000000)
        if self.died or u.reg_read(x.UC_X86_REG_RIP) != end:
            raise RuntimeError(f'dobby.dll did not come to an end ({self.died})')
        return u.reg_read(x.UC_X86_REG_RAX) & 0xffffffff


def leads(i):
    """where an instruction jumps or looks, if that depends on where it stands"""
    import capstone as cs
    import capstone.x86 as cx
    for o in i.operands:
        if o.type == cx.X86_OP_IMM and (i.group(cs.CS_GRP_JUMP) or i.group(cs.CS_GRP_CALL)): return o.imm
        if o.type == cx.X86_OP_MEM and o.mem.base == cx.X86_REG_RIP: return i.address + i.size + o.mem.disp


def faults(dobby, code, at, length):
    """what goes wrong when the function that begins with code, at this address, is hooked"""
    import capstone as cs
    md = cs.Cs(cs.CS_ARCH_X86, cs.CS_MODE_64); md.detail = True
    lib = Library(dobby); u = lib.u; here = FM + at - BASE
    u.mem_map(here & ~0xfff, 0x3000); u.mem_write(here, code[:0x1000])
    out = lib.HEAP + 0x100
    if lib.call(lib.exports['DobbyPrepare'], here, 0x7ffa00001230, out) or lib.call(lib.exports['DobbyCommit'], here):
        return ['the library refuses it']
    moved_to = struct.unpack('<Q', u.mem_read(out, 8))[0]
    now = bytes(u.mem_read(here, 64))
    over = max(i + 1 for i in range(64) if now[i] != code[i])
    was, size = [], 0
    for i in md.disasm(code[:64], here):
        if size >= over: break
        was.append(i); size += i.size
    moved = list(md.disasm(bytes(u.mem_read(moved_to, 160)), moved_to))[:len(was) + 1]
    bad = []
    for a, b in zip(was, moved):
        if a.mnemonic != b.mnemonic: bad.append(f'{a.mnemonic} becomes {b.mnemonic}')
        elif leads(a) != leads(b) if leads(a) is not None else a.bytes != b.bytes: bad.append(f'{a.mnemonic} at its beginning leads {(leads(b) or 0) - (leads(a) or 0):+} bytes off')
    back = moved[-1]
    if back.bytes[:2] != b'\xff\x25' or struct.unpack('<Q', u.mem_read(back.address + back.size, 8))[0] != here + size: bad.append('does not go back')
    if length < size: bad.append('is shorter than the jump')
    for i in md.disasm(code[:length], here):
        if i.group(cs.CS_GRP_JUMP) and here < (leads(i) or 0) < here + size: bad.append('jumps back into its beginning')
    return bad


def main(game, dobby, listing, version):
    import bisect
    import pefile
    pe = pefile.PE(game, fast_load=True); d = pe.OPTIONAL_HEADER.DATA_DIRECTORY[3]; raw = pe.get_data(d.VirtualAddress, d.Size)
    spans = sorted(p for p in (struct.unpack_from('<II', raw, i) for i in range(0, len(raw) - 11, 12)) if p[0]); starts = [p[0] for p in spans]
    want, found, kind = set(hooks.source()) | {CLOSED}, {}, ''
    for line in open(listing, encoding='utf-8'):
        if line.startswith('## '): kind = re.split(r'[./+]', line[3:].strip())[-1]
        elif (m := re.match(r'=== [^.]*\.(.+) @([0-9A-F]+)$', line)) and (kind, m[1]) in want: found.setdefault((kind, m[1]), []).append(int(m[2], 16))
    lines = []
    for t, n in sorted(want):
        said = []
        for at in found.get((t, n), []):
            rva = at - BASE; k = bisect.bisect_right(starts, rva) - 1
            length = spans[k][1] - rva if starts[k] == rva else 0x100
            if at: said += faults(dobby, pe.get_data(rva, max(length, 0x200)), at, length)
        lines.append(f'{t}.{n}\t' + ('not found' if (t, n) not in found else '; '.join(dict.fromkeys(said)) or 'ok'))
    with open(os.path.join(HERE, 'hooks.txt'), 'w', encoding='utf-8') as f:
        f.write(f'# FM {version}. Written by check.py: every function Outlier hooks, and what the hook library makes of it\n' + '\n'.join(lines) + '\n')
    if f'{CLOSED[0]}.{CLOSED[1]}\tok' in lines: sys.exit('the one that closed FM comes out right: this check is of no use as it is')
    print(len(lines), 'functions'); print('\n'.join(x for x in lines if not x.endswith('\tok')))


if __name__ == '__main__':
    if sys.argv[1:] == ['--names']:
        w = set(hooks.source()) | {CLOSED}
        print(r'(^|[./+])(' + '|'.join(sorted({re.escape(t) for t, _ in w})) + ')$'); print('^(' + '|'.join(sorted({re.escape(n) for _, n in w})) + ')$')
    else: main(*sys.argv[1:])
