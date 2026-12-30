// PumaType.String : Defines a string type for the Puma programming language.
//
// Puma standard library for the Puma programming language
//   as defined in the document "The Puma Programming Language Specification"
//   available at https://github.com/ThePumaProgrammingLanguage
//   
// Copyright © 2024-2026 by Darryl Anthony Burchfield
//
//   Licensed under the Apache License, Version 2.0 (the "License") WITH LLVM-exception;
//   you may not use this file except in compliance with the License.
//   You may obtain a copy of the License at
//       http://www.apache.org/licenses/LICENSE-2.0
//
//   Unless required by applicable law or agreed to in writing, software
//   distributed under the License is distributed on an "AS IS" BASIS,
//   WITHOUT WARRANTIES OR CONDITIONS OF ANY KIND, either express or implied.
//   See the License for the specific language governing permissions and
//   limitations under the License.

#ifndef PUMA_TYPE_STRING_HPP
#define PUMA_TYPE_STRING_HPP

#pragma once

#include "Character.hpp"
#include "StringIterator.hpp"
#include <cstdint>
#include <cstddef>
#include <cstring>
#include <new>

using namespace std;

namespace PumaType
{
#pragma pack(push, 1)
    union String
    {
    public:
		// Constructors
		// Default constructor - creates an empty string (short string with length 0).
        String() noexcept;
		// Copy constructor - creates a new String with the same content as the source. Can transfer ownership.
        String(String& source, bool moveOwner = false) noexcept;
		// Constructs a String from the raw UTF‑8 bytes and explicit length in bytes.
        String(const uint8_t* data, size_t dataSize) noexcept;
		// Constructs a String from the raw char bytes and explicit length in bytes.
        String(const char* data, size_t dataSize) noexcept;
		// Constructs a String from a PumaType::Character.
        String(const PumaType::Character& ch) noexcept;

		// Destructor - releases owned resources if this String is an owner of long string data.
        ~String() noexcept;

		// Assignment - does not transfer ownership.
        String& operator=(const String& source) noexcept;
		// Append a string to this string (concatenation). Returns a new String with the combined content.
		String& operator+=(const String& other) noexcept;
		// Concatenation operator - returns a new String that is the concatenation of two strings.
        String operator+(const String& other) const noexcept;
		// Get a copy of this string (copy constructor semantics).
        String ToString() noexcept;
        // Returns a pointer to the UTF-8 bytes of the string.
        // Do not delete the returned pointer; it is managed by the String class.
        // The returned pointer is valid as long as the String object is alive and not modified.
        // Return string that is not NUL-terminated; use Size() to determine the length in bytes.
        const uint8_t* ToUTF8() const noexcept;

        // Set ownership of the string data (for long strings) - 
        // if true, the String will manage memory and free it on destruction; 
        // if false, it will not free memory (caller must manage lifetime).
		void SetOwner() noexcept;
		// Set the string as a borrower (non-owner) - only applicable for long strings; 
        // short strings are value types and do not have an owner flag.
		void SetBorrower() noexcept;
		// Check if this String is an owner of its data (only applicable for long strings; 
        // short strings are value types and do not have an owner flag).
		bool IsOwner() const noexcept;

        // get str length - length in characters (code points)
        uint32_t Length() const noexcept;
        // get str size - length in bytes
        size_t Size() const noexcept;
		// used in for loop iteration - returns an iterator to the first code point in the string
		StringIterator begin() const noexcept;
		// used in for loop iteration - returns an iterator to one past the last code point in the string
		StringIterator end() const noexcept;
        // get variable size - number of bytes used to store the variable
        size_t SizeVar() const noexcept;

    private:
        // Layout (private)
		//   Short string: 15 bytes for code units + 1 byte for tag (length and flags)
		//   A UTF-8 code unit is 1 byte, so short strings can store 3 to 15 characters.
        struct { uint8_t tag; uint8_t codeUnits[15]; } shortStr;

    #if INTPTR_MAX == INT64_MAX
		//   Long string: 1 byte tag + 3 bytes reserved + 4 bytes for string size + 8 bytes for pointer (on 64-bit systems)
		//   The tag byte contains flags for long string and ownership, and the string size is stored in bytes.
        struct { uint8_t tag; uint8_t reserved[3]; uint32_t strSize; const uint8_t* ptr; } longStr;
    #elif INTPTR_MAX == INT32_MAX
		//   Long string: 1 byte tag + 3 bytes reserved + 4 bytes for string size + 4 bytes for pointer (on 32-bit systems)
        struct { uint8_t tag; uint8_t reserved[3]; uint32_t strSize; uint32_t reserved2; const uint8_t* ptr; } longStr;
    #else
    #error Unsupported pointer size
    #endif
        // copy or zero the union
        struct { uint64_t firstHalf; uint64_t secondHalf; } packedString;

        // Masks (private) - UPPER_CASE
        static constexpr uint8_t SHORT_MASK  = 0x80;
		static constexpr uint8_t SHORT_FLAG = 0x00; // Short strings have the LONG_FLAG bit cleared (SHORT_FLAG).
        static constexpr uint8_t LONG_MASK   = 0x80;
		static constexpr uint8_t LONG_FLAG = 0x80;
        static constexpr uint8_t OWNER_MASK = 0x40;
        static constexpr uint8_t OWNER_FLAG = 0x40;
        static constexpr uint8_t LONG_OWNER_MASK = (LONG_MASK | OWNER_MASK);
		static constexpr uint8_t LONG_OWNER_FLAG = (LONG_FLAG | OWNER_FLAG);
        static constexpr uint8_t LENGTH_MASK = 0x0F;

        // Helpers (private) - lowerCamelCase
        bool isShort() const noexcept;
        bool isLong()  const noexcept;
		bool isLongOwner() const noexcept;

        void release() noexcept;
    };
#pragma pack(pop)

} // namespace PumaType

#endif // PUMA_TYPE_STRING_HPP