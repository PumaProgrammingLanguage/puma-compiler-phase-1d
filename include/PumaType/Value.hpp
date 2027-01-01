// PumaType.Value : Defines the base value type for the Puma programming language.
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

#ifndef PUMA_TYPE_VALUE_HPP
#define PUMA_TYPE_VALUE_HPP

#pragma once

#include "String.hpp"

namespace PumaType
{
    // Base value type for the Puma programming language.
    struct Value
    {
    public:
        // Convert this value into a Puma String.
        String ToString() const noexcept;

        // Populate this value from a Puma String.
        void FromString(const String& source) noexcept;
    };
} // namespace PumaType

#endif // PUMA_TYPE_VALUE_HPP

