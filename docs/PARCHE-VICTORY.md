# Parche de E/S de `victory.exe` (v1.0.5)

`victory.exe` es Foxhound 0.8.3.5 compilado desde el fuente de referencia
`Flamingo64\Tools\foxhound-src-0835\readmet3xt-lab-foxhound-73ccc0c`, que vive fuera de
este repositorio. La v1.0.5 aplica tres cambios en
`crates/victory-hle/src/modules/xmem.rs`, todos sobre el archivo temporal que respalda las
páginas del título cuando `VICTORY_FILE_PHYSICAL=1`.

El objetivo es la **Crucial BX500** del PC objetivo: SATA, sin DRAM y con caché SLC
pequeña. Esa unidad sufre con operaciones de 4 KiB dispersas, con la compresión NTFS y con
un archivo fragmentado. Los tres cambios reducen el número y el coste de esas operaciones;
no aumentan la capacidad de la RAM ni convierten la BX500 en un NVMe.

## 1. Preasignación contigua y sin compresión

Se añade `prepare_file(&file, size)` y se llama antes de `set_len`:

```rust
fn prepare_file(file: &std::fs::File, size: usize) {
    use std::os::windows::io::AsRawHandle;
    use windows_sys::Win32::Storage::FileSystem::{
        FileAllocationInfo, SetFileInformationByHandle, FILE_ALLOCATION_INFO,
    };
    use windows_sys::Win32::System::IO::DeviceIoControl;
    const FSCTL_SET_COMPRESSION: u32 = 639_040;
    const COMPRESSION_FORMAT_NONE: u16 = 0;
    let handle = file.as_raw_handle() as HANDLE;
    let allocation = FILE_ALLOCATION_INFO { AllocationSize: size as i64 };
    // SAFETY: our file, open for writing; the structures and sizes match.
    unsafe {
        SetFileInformationByHandle(
            handle,
            FileAllocationInfo,
            &allocation as *const _ as *const core::ffi::c_void,
            std::mem::size_of::<FILE_ALLOCATION_INFO>() as u32,
        );
        let mut returned = 0u32;
        DeviceIoControl(
            handle,
            FSCTL_SET_COMPRESSION,
            &COMPRESSION_FORMAT_NONE as *const _ as *const core::ffi::c_void,
            std::mem::size_of::<u16>() as u32,
            std::ptr::null_mut(),
            0,
            &mut returned,
            std::ptr::null_mut(),
        );
    }
}
```

- `FileAllocationInfo` reserva el tamaño completo antes de la primera escritura: NTFS
  coloca el archivo en un solo run si hay espacio y no lo fragmenta página a página.
- `FSCTL_SET_COMPRESSION` con `COMPRESSION_FORMAT_NONE` evita que un directorio comprimido
  haga que cada página escrita cueste CPU y E/S aleatoria.

## 2. Fuera del indexador

Al crear el archivo se añade `FILE_ATTRIBUTE_NOT_CONTENT_INDEXED`:

```rust
const FILE_ATTRIBUTE_NOT_CONTENT_INDEXED: u32 = 0x0000_2000;
...
.attributes(FILE_ATTRIBUTE_TEMPORARY | FILE_ATTRIBUTE_NOT_CONTENT_INDEXED)
```

Windows Search deja de leer un archivo temporal de decenas de GB.

## 3. Prefetch agrupado

Se añade `prefetch(base, len)` y se llama tras comprometer un run de páginas, solo si la
sección tiene archivo detrás (`self.backing.is_some()`):

```rust
fn prefetch(base: usize, len: usize) {
    use windows_sys::Win32::System::Memory::{PrefetchVirtualMemory, WIN32_MEMORY_RANGE_ENTRY};
    use windows_sys::Win32::System::Threading::GetCurrentProcess;
    if len > (1 << 20) {
        return;
    }
    let entry = WIN32_MEMORY_RANGE_ENTRY {
        VirtualAddress: base as *mut core::ffi::c_void,
        NumberOfBytes: len,
    };
    // SAFETY: the range is a view of a section this process owns.
    unsafe {
        PrefetchVirtualMemory(GetCurrentProcess(), 1, &entry, 0);
    }
}
```

El fault path de Windows lee 4 KiB por página. El prefetch pide el run completo de una vez
(hasta 1 MiB); por encima de ese tamaño se deja al título, para no llenar la cola del disco.
Es best-effort: si falla, las páginas se leen igual.

## Compilación

El perfil `release` normal **no** activa LTO. El proyecto trae un perfil `dist` con
`lto = "fat"` y `codegen-units = 1`; hay que usarlo:

```powershell
$root = "C:\Users\Farra\Downloads\08 Auto\Flamingo64-repo"
$env:CARGO_HOME = Join-Path $root "artifacts\cargo-home"
$env:CARGO_TARGET_DIR = Join-Path $root "artifacts\foxhound-target-znver5-dist"
$env:RUSTFLAGS = "-C target-cpu=znver5 -C strip=symbols"
cargo +stable-x86_64-pc-windows-gnu build --profile dist `
  --target x86_64-pc-windows-gnu -p victory --locked --config profile.dist.debug=0
```

El binario queda en
`artifacts\foxhound-target-znver5-dist\x86_64-pc-windows-gnu\dist\victory.exe`.

Para una variante de validación sin AVX-512 (misma fuente, `target-cpu=x86-64-v3` y
`--profile release`) se usa otro `CARGO_TARGET_DIR`; sirve para ejecutar `inspect` en el
PC de desarrollo, que no tiene AVX-512.

## Verificación

- **Variante v3 en el i5-10210U**: arranca y `inspect` sobre `game_scarlett_master.exe`
  produce **96 líneas idénticas** al `victory.exe` oficial 0.8.3. La lógica del port no
  cambió; solo la E/S.
- **Binario Zen 5 en el i5**: `--version` termina con `0xC000001D`
  (`STATUS_ILLEGAL_INSTRUCTION`). Confirma que `target-cpu=znver5` se aplicó y que el
  binario exige AVX-512, que el Ryzen 7 9800X3D sí tiene.
- Los `zmm` que aparecen también en la variante v3 son código con despacho en tiempo de
  ejecución (BLAKE3 y similares), no una prueba del `target-cpu`.

## Límite

Si el working set activo del juego supera los 16 GB, las páginas tendrán que ir y volver
del disco igualmente. Estos cambios reducen las operaciones pequeñas y evitan las peores
(4 KiB dispersos, compresión, fragmentación), pero la medición real en la RTX 5070 + BX500
es la que decide si el modo 4 GB es usable.
