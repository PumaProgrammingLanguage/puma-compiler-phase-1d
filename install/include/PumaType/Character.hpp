// PumaType.Character : Defines a character type for the Puma programming language.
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

#ifndef PUMA_TYPE_CHARACTER_HPP
#define PUMA_TYPE_CHARACTER_HPP

#pragma once

#include <cstdint>

namespace PumaType
{
    // Forward declaration to avoid circular include with String.hpp
    union String;

    // Represents a UTF-8 character (code point) as a sequence of up to 4 bytes.
    union Character
    {
    public:
        // Lifetime
        Character() noexcept;
        Character(const Character& source) noexcept;
        Character(const uint8_t* data) noexcept;
        ~Character() noexcept;

        // Assignment
        Character& operator=(const Character& source) noexcept;

        // Convert this UTF-8 character into a Puma String.
        String ToString() const noexcept;

        // Returns a pointer to the UTF-8 bytes of the string.
        // Do not delete the returned pointer; it is managed by the String class.
        // The returned pointer is valid as long as the String object is alive and not modified.
        // Return string that is not NUL-terminated; use Size() to determine the length in bytes.
        const uint8_t* ToUTF8() const noexcept;

		// Returns the number of bytes in the UTF‑8 code unit sequence stored in Character.
		const uint8_t Size() const noexcept;

		// Returns the number of bytes in the UTF‑8 code unit sequence starting with 'c'.
		// Invalid leading bytes and continuation bytes return 1.
		static const uint8_t Size(const uint8_t c)  noexcept;

	private:
		// Raw 4-byte representation (e.g., UTF-8 bytes)
		uint8_t  codeUnits[4];
		// Packed 32-bit representation of the same 4 bytes
		//     Don't assume that the compiler will pack the bytes in the same order as codeUnits.
		//     Use the codeUnits array for proper byte order and indexing.
		//     Use the packedCharacter for fast copying.
		uint32_t packedCharacter;
	};
} // namespace PumaType

#endif // PUMA_TYPE_CHARACTER_HPP