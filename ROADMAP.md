# ROADMAP

## Vision
Where Nantuc is heading and what to expect.

## v1.0.0 - Must
- API freeze: The public API practically does not change, but there is no guarantee that changes will not be required.
- Documentation: System design rules, `live-objects.md`, documentation of dangerous and implicit places.

## v1.0.0 - Should
- none

## v1.0.0 - Stretch
- none

## After v1.0
- Compiler: Implement IR and AST optimization rules.
- `Hosting`: Modular/extensible builder.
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