// Test program to see how the vm responds handles a program that's looping infinitely.
// Compile with:
// C:\msys64\ucrt64\bin\gcc.exe inf.c -o inf.exe -nostdlib -ffreestanding -fno-builtin -Wl,-e,mainCRTStartup -Wl,--subsystem,console

void mainCRTStartup() {
	while (1) { }
}
