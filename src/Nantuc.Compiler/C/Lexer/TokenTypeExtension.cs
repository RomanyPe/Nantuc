namespace Nantuc.Compiler.C.Lexer;

public static class TokenTypeExtension
{
    extension(TokenType t)
    {
        public string AsText => t switch { 
            TokenType.Identifier => nameof(TokenType.Identifier), 
            TokenType.Number => nameof(TokenType.Number), 
            TokenType.String => nameof(TokenType.String), 
            TokenType.Char => nameof(TokenType.Char), 
            TokenType.Keyword => nameof(TokenType.Keyword), 
            TokenType.Operator => nameof(TokenType.Operator),
            TokenType.Punctuation => nameof(TokenType.Punctuation), 
            TokenType.Comment => nameof(TokenType.Comment), 
            TokenType.Whitespace => nameof(TokenType.Whitespace), 
            TokenType.EOF => nameof(TokenType.EOF), 
            TokenType.Arrow => nameof(TokenType.Arrow),
            _ => $"Unknown TokenType ({(int)t})"
        };
    }
}
