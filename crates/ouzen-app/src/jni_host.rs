//! Zero-dependency JNI launcher for the bundled OpenJDK 21 runtime
//! (`JavaRuntime\bin\server\jvm.dll` + `OuzenUI.jar`).
//!
//! Uses verified JDK 21 `JNINativeInterface_` / `JNIInvokeInterface_` vtable
//! indices and UTF-16 JNI string APIs so Arabic text and supplementary code
//! points round-trip without Modified UTF-8 mangling.

use std::ffi::{c_char, c_int, c_void, CString};
use std::path::Path;
use std::sync::{Mutex, OnceLock};

pub type InvokeHandler = Box<dyn Fn(&str) -> String + Send + Sync + 'static>;
pub type PollHandler = Box<dyn Fn() -> String + Send + Sync + 'static>;

static INVOKE_HANDLER: OnceLock<Mutex<Option<InvokeHandler>>> = OnceLock::new();
static POLL_HANDLER: OnceLock<Mutex<Option<PollHandler>>> = OnceLock::new();
#[cfg(windows)]
static JVM_MSG_BUF: OnceLock<Mutex<String>> = OnceLock::new();

// Verified against OpenJDK 21 jni.h
const JNI_VERSION_10: c_int = 0x000a_0000;
const JNI_OK: c_int = 0;

const VTABLE_INV_DESTROY_JAVA_VM: usize = 3;

const VTABLE_ENV_FIND_CLASS: usize = 6;
const VTABLE_ENV_EXCEPTION_OCCURRED: usize = 15;
const VTABLE_ENV_EXCEPTION_DESCRIBE: usize = 16;
const VTABLE_ENV_EXCEPTION_CLEAR: usize = 17;
const VTABLE_ENV_DELETE_LOCAL_REF: usize = 23;
const VTABLE_ENV_GET_OBJECT_CLASS: usize = 31;
const VTABLE_ENV_GET_METHOD_ID: usize = 33;
const VTABLE_ENV_CALL_OBJECT_METHOD_A: usize = 36;
const VTABLE_ENV_GET_STATIC_METHOD_ID: usize = 113;
const VTABLE_ENV_CALL_STATIC_VOID_METHOD_A: usize = 143;
const VTABLE_ENV_NEW_STRING: usize = 163;
const VTABLE_ENV_GET_STRING_LENGTH: usize = 164;
const VTABLE_ENV_GET_STRING_CHARS: usize = 165;
const VTABLE_ENV_RELEASE_STRING_CHARS: usize = 166;
const VTABLE_ENV_REGISTER_NATIVES: usize = 215;

type JniEnv = *mut *const *const c_void;
type JavaVm = *mut *const *const c_void;
type JObject = *mut c_void;
type JClass = JObject;
type JString = JObject;
type JMethodId = *mut c_void;
type JBoolean = u8;
type JSize = i32;

#[repr(C)]
struct JavaVmOption {
    option_string: *mut c_char,
    extra_info: *mut c_void,
}

#[repr(C)]
struct JavaVmInitArgs {
    version: c_int,
    n_options: c_int,
    options: *mut JavaVmOption,
    ignore_unrecognized: JBoolean,
}

#[repr(C)]
struct JniNativeMethod {
    name: *mut c_char,
    signature: *mut c_char,
    fn_ptr: *mut c_void,
}

#[repr(C)]
#[derive(Copy, Clone)]
union JValue {
    l: JObject,
}

type FnCreateJavaVm =
    unsafe extern "system" fn(*mut JavaVm, *mut *mut c_void, *mut c_void) -> c_int;
type FnDestroyJavaVm = unsafe extern "system" fn(JavaVm) -> c_int;
type FnFindClass = unsafe extern "system" fn(JniEnv, *const c_char) -> JClass;
type FnExceptionOccurred = unsafe extern "system" fn(JniEnv) -> JObject;
type FnExceptionDescribe = unsafe extern "system" fn(JniEnv);
type FnExceptionClear = unsafe extern "system" fn(JniEnv);
type FnDeleteLocalRef = unsafe extern "system" fn(JniEnv, JObject);
type FnGetObjectClass = unsafe extern "system" fn(JniEnv, JObject) -> JClass;
type FnGetMethodId =
    unsafe extern "system" fn(JniEnv, JClass, *const c_char, *const c_char) -> JMethodId;
type FnCallObjectMethodA =
    unsafe extern "system" fn(JniEnv, JObject, JMethodId, *const JValue) -> JObject;
type FnGetStaticMethodId =
    unsafe extern "system" fn(JniEnv, JClass, *const c_char, *const c_char) -> JMethodId;
type FnCallStaticVoidMethodA =
    unsafe extern "system" fn(JniEnv, JClass, JMethodId, *const JValue);
type FnNewString = unsafe extern "system" fn(JniEnv, *const u16, JSize) -> JString;
type FnGetStringLength = unsafe extern "system" fn(JniEnv, JString) -> JSize;
type FnGetStringChars = unsafe extern "system" fn(JniEnv, JString, *mut JBoolean) -> *const u16;
type FnReleaseStringChars = unsafe extern "system" fn(JniEnv, JString, *const u16);
type FnRegisterNatives =
    unsafe extern "system" fn(JniEnv, JClass, *const JniNativeMethod, c_int) -> c_int;

#[inline]
unsafe fn env_fn<T: Copy>(env: JniEnv, index: usize) -> T {
    let table = *env;
    let ptr = *table.add(index);
    std::mem::transmute_copy(&ptr)
}

#[inline]
unsafe fn vm_fn<T: Copy>(vm: JavaVm, index: usize) -> T {
    let table = *vm;
    let ptr = *table.add(index);
    std::mem::transmute_copy(&ptr)
}

/// Convert a Java `jstring` to a Rust `String` using UTF-16 (`GetStringChars`).
unsafe fn jstring_to_rust(env: JniEnv, js: JString) -> String {
    if js.is_null() {
        return String::new();
    }
    let len_fn: FnGetStringLength = env_fn(env, VTABLE_ENV_GET_STRING_LENGTH);
    let chars_fn: FnGetStringChars = env_fn(env, VTABLE_ENV_GET_STRING_CHARS);
    let rel_fn: FnReleaseStringChars = env_fn(env, VTABLE_ENV_RELEASE_STRING_CHARS);

    let len = len_fn(env, js);
    if len <= 0 {
        return String::new();
    }
    let mut is_copy: JBoolean = 0;
    let ptr = chars_fn(env, js, &mut is_copy);
    if ptr.is_null() {
        return String::new();
    }
    let slice = std::slice::from_raw_parts(ptr, len as usize);
    let out = String::from_utf16_lossy(slice);
    rel_fn(env, js, ptr);
    out
}

/// Convert a Rust `&str` to a Java `jstring` using UTF-16 (`NewString`).
unsafe fn rust_to_jstring(env: JniEnv, s: &str) -> JString {
    let new_fn: FnNewString = env_fn(env, VTABLE_ENV_NEW_STRING);
    let utf16: Vec<u16> = s.encode_utf16().collect();
    let len = utf16.len().min(i32::MAX as usize) as JSize;
    new_fn(env, utf16.as_ptr(), len)
}

unsafe fn clear_and_describe_exception(env: JniEnv) -> Option<String> {
    let occ_fn: FnExceptionOccurred = env_fn(env, VTABLE_ENV_EXCEPTION_OCCURRED);
    let exc = occ_fn(env);
    if exc.is_null() {
        return None;
    }

    let desc_fn: FnExceptionDescribe = env_fn(env, VTABLE_ENV_EXCEPTION_DESCRIBE);
    let clear_fn: FnExceptionClear = env_fn(env, VTABLE_ENV_EXCEPTION_CLEAR);
    let del_fn: FnDeleteLocalRef = env_fn(env, VTABLE_ENV_DELETE_LOCAL_REF);
    let get_cls_fn: FnGetObjectClass = env_fn(env, VTABLE_ENV_GET_OBJECT_CLASS);
    let get_mid_fn: FnGetMethodId = env_fn(env, VTABLE_ENV_GET_METHOD_ID);
    let call_obj_fn: FnCallObjectMethodA = env_fn(env, VTABLE_ENV_CALL_OBJECT_METHOD_A);

    desc_fn(env);
    clear_fn(env);

    let mut detail = String::new();
    let cls = get_cls_fn(env, exc);
    if !cls.is_null() {
        let m_name = CString::new("toString").unwrap();
        let m_sig = CString::new("()Ljava/lang/String;").unwrap();
        let mid = get_mid_fn(env, cls, m_name.as_ptr(), m_sig.as_ptr());
        if !mid.is_null() {
            let str_obj = call_obj_fn(env, exc, mid, std::ptr::null());
            let secondary = occ_fn(env);
            if !secondary.is_null() {
                clear_fn(env);
                del_fn(env, secondary);
            } else if !str_obj.is_null() {
                detail = jstring_to_rust(env, str_obj);
                del_fn(env, str_obj);
            }
        } else {
            let secondary = occ_fn(env);
            if !secondary.is_null() {
                clear_fn(env);
                del_fn(env, secondary);
            }
        }
        del_fn(env, cls);
    }
    del_fn(env, exc);

    if detail.is_empty() {
        Some("Unknown Java exception".to_string())
    } else {
        Some(detail)
    }
}

unsafe extern "system" fn native_invoke(env: JniEnv, _cls: JClass, req: JString) -> JString {
    let req_str = jstring_to_rust(env, req);
    let res = std::panic::catch_unwind(|| {
        if let Some(lock) = INVOKE_HANDLER.get() {
            if let Ok(guard) = lock.lock() {
                if let Some(handler) = guard.as_ref() {
                    return handler(&req_str);
                }
            }
        }
        r#"{"ok":false,"error":"NativeBridge handler not registered"}"#.to_string()
    })
    .unwrap_or_else(|_| r#"{"ok":false,"error":"Rust panic inside NativeBridge.invoke"}"#.to_string());
    rust_to_jstring(env, &res)
}

unsafe extern "system" fn native_poll_events(env: JniEnv, _cls: JClass) -> JString {
    let res = std::panic::catch_unwind(|| {
        if let Some(lock) = POLL_HANDLER.get() {
            if let Ok(guard) = lock.lock() {
                if let Some(handler) = guard.as_ref() {
                    return handler();
                }
            }
        }
        "[]".to_string()
    })
    .unwrap_or_else(|_| "[]".to_string());
    rust_to_jstring(env, &res)
}

/// Launches the embedded JVM, registers `com.ouzen.ui.NativeBridge` native callbacks,
/// invokes `com.ouzen.ui.OuzenApp.launch(launchJson)`, and optionally destroys the JVM.
#[allow(dead_code)]
pub fn run_java_ui(
    jvm_path: &Path,
    jar_path: &Path,
    main_class: &str,
    launch_json: &str,
    on_invoke: InvokeHandler,
    on_poll: PollHandler,
) -> Result<(), String> {
    run_java_ui_ex(jvm_path, jar_path, main_class, launch_json, on_invoke, on_poll, true)
}

pub fn run_java_ui_ex(
    jvm_path: &Path,
    jar_path: &Path,
    main_class: &str,
    launch_json: &str,
    on_invoke: InvokeHandler,
    on_poll: PollHandler,
    destroy_vm: bool,
) -> Result<(), String> {
    if !jvm_path.is_file() {
        return Err(format!("JVM library not found: {}", jvm_path.display()));
    }
    if !jar_path.is_file() {
        return Err(format!("UI JAR not found: {}", jar_path.display()));
    }

    // Remove global Java environment variables from both Win32 PEB and UCRT _environ
    // so system JDK 8/17 flags cannot break JNI_CreateJavaVM.
    for key in [
        "_JAVA_OPTIONS",
        "JAVA_TOOL_OPTIONS",
        "JDK_JAVA_OPTIONS",
        "CLASSPATH",
        "JAVA_HOME",
    ] {
        clear_env_everywhere(key);
    }

    *INVOKE_HANDLER
        .get_or_init(|| Mutex::new(None))
        .lock()
        .unwrap_or_else(|e| e.into_inner()) = Some(on_invoke);
    *POLL_HANDLER
        .get_or_init(|| Mutex::new(None))
        .lock()
        .unwrap_or_else(|e| e.into_inner()) = Some(on_poll);

    let create_vm = load_create_java_vm(jvm_path)?;
    let cp_value = resolve_classpath(jar_path);

    #[allow(unused_mut)]
    let mut option_strings = vec![
        format!("-Djava.class.path={cp_value}"),
        "-Dsun.java2d.d3d=false".to_string(),
        "-Dsun.java2d.noddraw=true".to_string(),
        "-Dsun.java2d.uiScale.enabled=true".to_string(),
        "-Dfile.encoding=UTF-8".to_string(),
        "-Xmx256m".to_string(),
    ];
    #[cfg(unix)]
    {
        if std::env::var_os("DISPLAY").is_none() {
            option_strings.push("-Djava.awt.headless=true".to_string());
        }
    }

    let c_options: Vec<CString> = option_strings
        .iter()
        .map(|s| CString::new(s.as_str()).map_err(|e| format!("Invalid JVM option: {e}")))
        .collect::<Result<_, _>>()?;
    let mut vm_options: Vec<JavaVmOption> = c_options
        .iter()
        .map(|cs| JavaVmOption {
            option_string: cs.as_ptr() as *mut c_char,
            extra_info: std::ptr::null_mut(),
        })
        .collect();

    #[cfg(windows)]
    let c_vfprintf = CString::new("vfprintf").unwrap();
    #[cfg(windows)]
    {
        if let Ok(mut buf) = JVM_MSG_BUF.get_or_init(|| Mutex::new(String::new())).lock() {
            buf.clear();
        }
        vm_options.push(JavaVmOption {
            option_string: c_vfprintf.as_ptr() as *mut c_char,
            extra_info: jvm_vfprintf_hook as *const () as *mut c_void,
        });
    }

    let mut init_args = JavaVmInitArgs {
        version: JNI_VERSION_10,
        n_options: vm_options.len() as c_int,
        options: vm_options.as_mut_ptr(),
        ignore_unrecognized: 1,
    };

    let mut vm: JavaVm = std::ptr::null_mut();
    let mut env_raw: *mut c_void = std::ptr::null_mut();
    let status = unsafe { create_vm(&mut vm, &mut env_raw, &mut init_args as *mut _ as *mut c_void) };
    if status != JNI_OK || vm.is_null() || env_raw.is_null() {
        #[cfg(windows)]
        let jvm_msg = JVM_MSG_BUF
            .get()
            .and_then(|m| m.lock().ok())
            .map(|s| s.trim().to_string())
            .unwrap_or_default();
        #[cfg(not(windows))]
        let jvm_msg = String::new();
        if jvm_msg.is_empty() {
            return Err(format!("JNI_CreateJavaVM failed with code {status} (cp={cp_value})"));
        } else {
            return Err(format!(
                "JNI_CreateJavaVM failed with code {status} (cp={cp_value}): {jvm_msg}"
            ));
        }
    }
    let env: JniEnv = env_raw as JniEnv;

    let result = unsafe { register_and_launch(env, main_class, launch_json) };

    if destroy_vm {
        unsafe {
            let destroy: FnDestroyJavaVm = vm_fn(vm, VTABLE_INV_DESTROY_JAVA_VM);
            let _ = destroy(vm);
        }
    }
    result
}

fn clear_env_everywhere(key: &str) {
    std::env::remove_var(key);
    #[cfg(windows)]
    {
        extern "C" {
            fn _putenv_s(varname: *const c_char, value: *const c_char) -> c_int;
        }
        if let Ok(ck) = CString::new(key) {
            unsafe {
                let _ = _putenv_s(ck.as_ptr(), b"\0".as_ptr() as *const c_char);
            }
        }
    }
}

#[cfg(windows)]
unsafe extern "system" fn jvm_vfprintf_hook(
    _fp: *mut c_void,
    fmt: *const c_char,
    args: *mut c_void,
) -> c_int {
    extern "C" {
        fn __stdio_common_vsprintf(
            options: u64,
            buffer: *mut c_char,
            buffer_count: usize,
            format: *const c_char,
            locale: *mut c_void,
            arg_list: *mut c_void,
        ) -> c_int;
    }
    if fmt.is_null() {
        return 0;
    }
    let mut stack_buf = [0u8; 2048];
    // _CRT_INTERNAL_PRINTF_LEGACY_VSPRINTF_NULL_TERMINATION | _CRT_INTERNAL_PRINTF_STANDARD_SNPRINTF_BEHAVIOR
    let n = __stdio_common_vsprintf(
        0x0003,
        stack_buf.as_mut_ptr() as *mut c_char,
        stack_buf.len() - 1,
        fmt,
        std::ptr::null_mut(),
        args,
    );
    if n > 0 {
        let len = (n as usize).min(stack_buf.len() - 1);
        let text = String::from_utf8_lossy(&stack_buf[..len]);
        if let Some(lock) = JVM_MSG_BUF.get() {
            if let Ok(mut buf) = lock.lock() {
                if buf.len() < 4096 {
                    buf.push_str(&text);
                }
            }
        }
    }
    n
}

fn resolve_classpath(jar_path: &Path) -> String {
    #[cfg(windows)]
    {
        if let (Some(app_dir), Some(fname)) = (jar_path.parent(), jar_path.file_name()) {
            let fname_str = fname.to_string_lossy();
            if app_dir.is_dir() && fname_str.is_ascii() {
                if std::env::set_current_dir(app_dir).is_ok() {
                    return fname_str.to_string();
                }
            }
        }
        let raw = jar_path.to_string_lossy().to_string();
        if !raw.is_ascii() {
            if let Some(short) = get_short_path_w(jar_path) {
                return short;
            }
        }
        raw
    }
    #[cfg(not(windows))]
    {
        jar_path.to_string_lossy().to_string()
    }
}

#[cfg(windows)]
fn get_short_path_w(path: &Path) -> Option<String> {
    use windows::core::PCWSTR;
    use windows::Win32::Storage::FileSystem::GetShortPathNameW;

    let wide: Vec<u16> = path
        .to_string_lossy()
        .encode_utf16()
        .chain(std::iter::once(0))
        .collect();
    unsafe {
        let needed = GetShortPathNameW(PCWSTR(wide.as_ptr()), None);
        if needed == 0 {
            return None;
        }
        let mut buf = vec![0u16; needed as usize];
        let written = GetShortPathNameW(PCWSTR(wide.as_ptr()), Some(&mut buf));
        if written == 0 {
            return None;
        }
        Some(String::from_utf16_lossy(&buf[..written as usize]))
    }
}

unsafe fn register_and_launch(env: JniEnv, main_class: &str, launch_json: &str) -> Result<(), String> {
    let find_class: FnFindClass = env_fn(env, VTABLE_ENV_FIND_CLASS);
    let del_ref: FnDeleteLocalRef = env_fn(env, VTABLE_ENV_DELETE_LOCAL_REF);
    let reg_natives: FnRegisterNatives = env_fn(env, VTABLE_ENV_REGISTER_NATIVES);
    let get_static_mid: FnGetStaticMethodId = env_fn(env, VTABLE_ENV_GET_STATIC_METHOD_ID);
    let call_static_void: FnCallStaticVoidMethodA = env_fn(env, VTABLE_ENV_CALL_STATIC_VOID_METHOD_A);

    let bridge_name = CString::new("com/ouzen/ui/NativeBridge").unwrap();
    let bridge_cls = find_class(env, bridge_name.as_ptr());
    let exc = clear_and_describe_exception(env);
    if bridge_cls.is_null() || exc.is_some() {
        let detail = exc.unwrap_or_else(|| "class not found on classpath".into());
        return Err(format!("Failed to find Java class com/ouzen/ui/NativeBridge: {detail}"));
    }

    let n_invoke = CString::new("invoke").unwrap();
    let s_invoke = CString::new("(Ljava/lang/String;)Ljava/lang/String;").unwrap();
    let n_poll = CString::new("pollEvents").unwrap();
    let s_poll = CString::new("()Ljava/lang/String;").unwrap();

    let methods = [
        JniNativeMethod {
            name: n_invoke.as_ptr() as *mut c_char,
            signature: s_invoke.as_ptr() as *mut c_char,
            fn_ptr: native_invoke as *mut c_void,
        },
        JniNativeMethod {
            name: n_poll.as_ptr() as *mut c_char,
            signature: s_poll.as_ptr() as *mut c_char,
            fn_ptr: native_poll_events as *mut c_void,
        },
    ];

    let rc = reg_natives(env, bridge_cls, methods.as_ptr(), methods.len() as c_int);
    del_ref(env, bridge_cls);
    let exc = clear_and_describe_exception(env);
    if rc != JNI_OK || exc.is_some() {
        let detail = exc.unwrap_or_else(|| format!("code {rc}"));
        return Err(format!("RegisterNatives failed: {detail}"));
    }

    let main_name = CString::new(main_class).map_err(|e| format!("Invalid main class: {e}"))?;
    let app_cls = find_class(env, main_name.as_ptr());
    let exc = clear_and_describe_exception(env);
    if app_cls.is_null() || exc.is_some() {
        let detail = exc.unwrap_or_else(|| "class not found on classpath".into());
        return Err(format!("Failed to find Java class {main_class}: {detail}"));
    }

    let method_name = CString::new("launch").unwrap();
    let method_sig = CString::new("(Ljava/lang/String;)V").unwrap();
    let launch_mid = get_static_mid(env, app_cls, method_name.as_ptr(), method_sig.as_ptr());
    let exc = clear_and_describe_exception(env);
    if launch_mid.is_null() || exc.is_some() {
        del_ref(env, app_cls);
        let detail = exc.unwrap_or_else(|| "method not found".into());
        return Err(format!("Failed to find {main_class}.launch(String): {detail}"));
    }

    let j_arg = rust_to_jstring(env, launch_json);
    let exc = clear_and_describe_exception(env);
    if j_arg.is_null() || exc.is_some() {
        del_ref(env, app_cls);
        let detail = exc.unwrap_or_else(|| "null string returned".into());
        return Err(format!("Failed to allocate launch JSON string: {detail}"));
    }
    let args = [JValue { l: j_arg }];
    call_static_void(env, app_cls, launch_mid, args.as_ptr());
    let exc = clear_and_describe_exception(env);
    del_ref(env, j_arg);
    del_ref(env, app_cls);

    if let Some(detail) = exc {
        Err(format!("{main_class}.launch threw a Java exception: {detail}"))
    } else {
        Ok(())
    }
}

#[cfg(windows)]
fn load_create_java_vm(jvm_path: &Path) -> Result<FnCreateJavaVm, String> {
    use windows::core::{s, PCWSTR};
    use windows::Win32::System::LibraryLoader::{
        GetProcAddress, LoadLibraryExW, LoadLibraryW, SetDllDirectoryW,
        LOAD_WITH_ALTERED_SEARCH_PATH,
    };

    // Prepend JavaRuntime\bin and JavaRuntime\bin\server to PATH and set DLL search directory
    // so bundled CRT/JLI/AWT libraries always take precedence over system installs.
    if let Some(server_dir) = jvm_path.parent() {
        if let Some(bin_dir) = server_dir.parent() {
            let old_path = std::env::var_os("PATH").unwrap_or_default();
            let new_path = format!(
                "{};{};{}",
                bin_dir.to_string_lossy(),
                server_dir.to_string_lossy(),
                old_path.to_string_lossy()
            );
            std::env::set_var("PATH", new_path);

            let wide_dir: Vec<u16> = bin_dir
                .to_string_lossy()
                .encode_utf16()
                .chain(std::iter::once(0))
                .collect();
            unsafe {
                let _ = SetDllDirectoryW(PCWSTR(wide_dir.as_ptr()));
            }

            // Preload bundled CRT & JLI DLLs if present so jvm.dll binds to the bundled copies.
            for dll in ["vcruntime140.dll", "vcruntime140_1.dll", "msvcp140.dll", "jli.dll"] {
                let candidate = bin_dir.join(dll);
                if candidate.is_file() {
                    let wide_dll: Vec<u16> = candidate
                        .to_string_lossy()
                        .encode_utf16()
                        .chain(std::iter::once(0))
                        .collect();
                    unsafe {
                        let _ = LoadLibraryExW(
                            PCWSTR(wide_dll.as_ptr()),
                            None,
                            LOAD_WITH_ALTERED_SEARCH_PATH,
                        );
                    }
                }
            }
        }
    }

    let wide_jvm: Vec<u16> = jvm_path
        .to_string_lossy()
        .encode_utf16()
        .chain(std::iter::once(0))
        .collect();
    unsafe {
        let module = LoadLibraryExW(
            PCWSTR(wide_jvm.as_ptr()),
            None,
            LOAD_WITH_ALTERED_SEARCH_PATH,
        )
        .or_else(|_| LoadLibraryW(PCWSTR(wide_jvm.as_ptr())))
        .map_err(|e| format!("LoadLibrary({}) failed: {e}", jvm_path.display()))?;
        let sym = GetProcAddress(module, s!("JNI_CreateJavaVM"))
            .ok_or_else(|| "JNI_CreateJavaVM symbol not found in jvm.dll".to_string())?;
        Ok(std::mem::transmute(sym))
    }
}

#[cfg(unix)]
fn load_create_java_vm(jvm_path: &Path) -> Result<FnCreateJavaVm, String> {
    extern "C" {
        fn dlopen(filename: *const c_char, flag: c_int) -> *mut c_void;
        fn dlsym(handle: *mut c_void, symbol: *const c_char) -> *mut c_void;
        fn dlerror() -> *const c_char;
    }
    const RTLD_NOW: c_int = 2;
    const RTLD_GLOBAL: c_int = 0x100;

    let path_c = CString::new(jvm_path.to_string_lossy().as_bytes())
        .map_err(|e| format!("Invalid libjvm path: {e}"))?;
    unsafe {
        let handle = dlopen(path_c.as_ptr(), RTLD_NOW | RTLD_GLOBAL);
        if handle.is_null() {
            let err = dlerror();
            let msg = if err.is_null() {
                "unknown dlopen error".into()
            } else {
                std::ffi::CStr::from_ptr(err).to_string_lossy().to_string()
            };
            return Err(format!("dlopen({}) failed: {msg}", jvm_path.display()));
        }
        let sym = dlsym(handle, b"JNI_CreateJavaVM\0".as_ptr() as *const c_char);
        if sym.is_null() {
            return Err("JNI_CreateJavaVM symbol not found in libjvm.so".into());
        }
        Ok(std::mem::transmute(sym))
    }
}
