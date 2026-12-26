# ROADMAP

## Vision
Where Nantuc is heading and what to expect.

## v1.0.0 - Must
- Names/Namespace: Finalize naming and class object model changes.
- API freeze: The public API practically does not change, but there is no guarantee that changes will not be required.
- VM Security: address issues with `OpCode.*_UNSAFE` (either remove them or keep them, subject to `-p:ENABLE_UNSAFE_OPCODES=false`).
- Documentation: System design rules, `live-objects.md`, documentation of dangerous and implicit places.

## v1.0.0 - Should
- Compiler: arrays in structs.
- Compiler: preprocessor directives: `#if`, `#endif`, etc.

## v1.0.0 - Stretch
- Compiler: ternary operators.
- Compiler: Implement IR and AST optimization rules.

## After v1.0
- `VmApplication`: Modular/extensible builder.
- runtimes:
	- DynamicMethod implementation;
	- fast unsafe interpreter;
	- custom JIT in C (separate project).
- `Compiler`:
	- gradually closing `NotSupported` branches for: structs, arrays
	- attributes `[[ ... ]]`
	- `namespace` definition
	- improving code generation algorithms
	- generics + compile-time-only interfaces
	- constructs:
		- constructors for structs
		- array initialization using `[...]` and `{ ... }`
		- methods inside structs
		- `typedef`
		- `switch`
		- `enum`