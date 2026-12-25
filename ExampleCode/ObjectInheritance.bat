@echo off
puma -emit-c ObjectInheritanceBase.puma
puma -emit-c ObjectInheritanceMiddle.puma
puma -emit-c ObjectInheritanceLeaf.puma
puma ObjectInheritance.puma ObjectInheritanceBase.cpp ObjectInheritanceMiddle.cpp ObjectInheritanceLeaf.cpp -o ObjectInheritance.exe
