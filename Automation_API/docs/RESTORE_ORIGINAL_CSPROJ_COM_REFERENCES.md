# Restore original project references

This patch reverts the project file back to the legacy .NET Framework/COM-reference style used by the original Automation_API project.

It removes the custom EwAPI.dll MSBuild requirement and restores EwAPI as a COMReference.

It also keeps ReleaseNoCom|x64 for compile-only tests and uses wildcards for Domain and Services so newly added diagnostic files are compiled without hand-editing the project file each time.
