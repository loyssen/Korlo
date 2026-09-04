fn main() {
    // csbindgen 构建时自动生成 C# 绑定文件
    csbindgen::Builder::default()
        .csharp_dll_name("algorithms")
        .csharp_class_name("NativeMethods")
        .csharp_namespace("KFramwork")
        .write_to_file("../Assets/Scripts/Generated/RustBindings.cs")
        .unwrap();
}
