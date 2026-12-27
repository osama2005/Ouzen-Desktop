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

// Verified against OpenJDK 21 jni.h
const JNI_VERSION_10: c_int = 0x000a_0000;
const JNI_OK: c_int = 0;

const VTABLE_INV_DESTROY_JAVA_VM: usize = 3;

const VTABLE_ENV_FIND_CLASS: usize = 6;
const VTABLE_ENV_EXCEPTION_OCCURRED: usize = 15;
const VTABLE_ENV_EXCEPTION_DESCRIBE: usize = 16;
const VTABLE_ENV_EXCEPTION_CLEAR: usize = 17;
const VTABLE_ENV_DELETE_LOCAL_REF: usize = 23;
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

unsafe fn clear_and_describe_exception(env: JniEnv) -> bool {
    let occ_fn: FnExceptionOccurred = env_fn(env, VTABLE_ENV_EXCEPTION_OCCURRED);
    let exc = occ_fn(env);
    if !exc.is_null() {
        let desc_fn: FnExceptionDescribe = env_fn(env, VTABLE_ENV_EXCEPTION_DESCRIBE);
        let clear_fn: FnExceptionClear = env_fn(env, VTABLE_ENV_EXCEPTION_CLEAR);
        let del_fn: FnDeleteLocalRef = env_fn(env, VTABLE_ENV_DELETE_LOCAL_REF);
        desc_fn(env);
        clear_fn(env);
        del_fn(env, exc);
        return true;
    }
    false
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

    *INVOKE_HANDLER.get_or_init(|| Mutex::new(None)).lock().unwrap() = Some(on_invoke);
    *POLL_HANDLER.get_or_init(|| Mutex::new(None)).lock().unwrap() = Some(on_poll);

    let create_vm = load_create_java_vm(jvm_path)?;

    #[allow(unused_mut)]
    let mut option_strings = vec![
        format!("-Djava.class.path={}", jar_path.to_string_lossy()),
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
        return Err(format!("JNI_CreateJavaVM failed with code {status}"));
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

unsafe fn register_and_launch(env: JniEnv, main_class: &str, launch_json: &str) -> Result<(), String> {
    let find_class: FnFindClass = env_fn(env, VTABLE_ENV_FIND_CLASS);
    let del_ref: FnDeleteLocalRef = env_fn(env, VTABLE_ENV_DELETE_LOCAL_REF);
    let reg_natives: FnRegisterNatives = env_fn(env, VTABLE_ENV_REGISTER_NATIVES);
    let get_static_mid: FnGetStaticMethodId = env_fn(env, VTABLE_ENV_GET_STATIC_METHOD_ID);
    let call_static_void: FnCallStaticVoidMethodA = env_fn(env, VTABLE_ENV_CALL_STATIC_VOID_METHOD_A);

    let bridge_name = CString::new("com/ouzen/ui/NativeBridge").unwrap();
    let bridge_cls = find_class(env, bridge_name.as_ptr());
    if bridge_cls.is_null() || clear_and_describe_exception(env) {
        return Err("Failed to find Java class com/ouzen/ui/NativeBridge".into());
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
    if rc != JNI_OK || clear_and_describe_exception(env) {
        return Err(format!("RegisterNatives failed with code {rc}"));
    }

    let main_name = CString::new(main_class).map_err(|e| format!("Invalid main class: {e}"))?;
    let app_cls = find_class(env, main_name.as_ptr());
    if app_cls.is_null() || clear_and_describe_exception(env) {
        return Err(format!("Failed to find Java class {main_class}"));
    }

    let method_name = CString::new("launch").unwrap();
    let method_sig = CString::new("(Ljava/lang/String;)V").unwrap();
    let launch_mid = get_static_mid(env, app_cls, method_name.as_ptr(), method_sig.as_ptr());
    if launch_mid.is_null() || clear_and_describe_exception(env) {
        del_ref(env, app_cls);
        return Err(format!("Failed to find {main_class}.launch(String)"));
    }

    let j_arg = rust_to_jstring(env, launch_json);
    if j_arg.is_null() || clear_and_describe_exception(env) {
        del_ref(env, app_cls);
        return Err("Failed to allocate launch JSON string".into());
    }
    let args = [JValue { l: j_arg }];
    call_static_void(env, app_cls, launch_mid, args.as_ptr());
    let threw = clear_and_describe_exception(env);
    del_ref(env, j_arg);
    del_ref(env, app_cls);

    if threw {
        Err(format!("{main_class}.launch threw a Java exception"))
    } else {
        Ok(())
    }
}

#[cfg(windows)]
fn load_create_java_vm(jvm_path: &Path) -> Result<FnCreateJavaVm, String> {
    use windows::core::{s, PCWSTR};
    use windows::Win32::System::LibraryLoader::{
        GetProcAddress, LoadLibraryW, SetDllDirectoryW,
    };

    // Ensure JavaRuntime\bin (awt.dll, java.dll, verify.dll, vcruntime140.dll) resolves cleanly.
    if let Some(bin_dir) = jvm_path.parent().and_then(Path::parent) {
        let wide_dir: Vec<u16> = bin_dir
            .to_string_lossy()
            .encode_utf16()
            .chain(std::iter::once(0))
            .collect();
        unsafe {
            let _ = SetDllDirectoryW(PCWSTR(wide_dir.as_ptr()));
        }
    }

    let wide_jvm: Vec<u16> = jvm_path
        .to_string_lossy()
        .encode_utf16()
        .chain(std::iter::once(0))
        .collect();
    unsafe {
        let module = LoadLibraryW(PCWSTR(wide_jvm.as_ptr()))
            .map_err(|e| format!("LoadLibraryW({}) failed: {e}", jvm_path.display()))?;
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
